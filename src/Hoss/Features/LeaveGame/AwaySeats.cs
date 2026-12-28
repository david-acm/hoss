using Hoss.Domain;
using Polecat;
using Polecat.Services;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.LeaveGame;

/// <summary>What became of a seat whose player was away too long.</summary>
public enum AwayEnd
{
  /// <summary>There was nothing to leave: left already (by the button), or the game is won.</summary>
  Over,

  /// <summary>The seat was left. It is its player's again as soon as they are back, unless a bot has it.</summary>
  Left,

  /// <summary>The game has not started: a lobby seat is never left. Counted again once it starts.</summary>
  InTheLobby,
}

/// <summary>
/// The seats whose player has no page on screen (docs/away.md): the app closed or minimized, the tab closed or hidden. Each seat's pages say
/// whether they are on screen (<see cref="PageShown"/>), and a page's connection that ends is a page gone. Once no page of a
/// seat has been on screen for <see cref="AwayTime.Limit"/>, <paramref name="leave"/> leaves the game for that player, as the
/// Leave game button does. One page back on screen in time, any of them, and nothing happens; back later, and
/// <paramref name="comeBack"/> takes the seat back for them. Only a seat left here comes back by itself: whoever tapped Leave
/// game meant it, and has COME BACK TO YOUR SEAT.
/// </summary>
/// <remarks>
/// Counted here and not on the phone, which stops an app soon after it leaves the screen. In memory (one app copy, ADR 0006): a
/// restart forgets every count (and which seats were left here: their players tap to come back), and the pages still open say so
/// again as they reconnect. A stopping host ends every
/// connection itself, so nobody is away because of that: from <paramref name="stopping"/> on, nothing is counted and nobody leaves.
/// A seat no page ever spoke for (an app from before this, a test's plain client) is never counted.
/// </remarks>
public sealed class AwaySeats(AwayTime time, TimeProvider clock, Func<int, PlayerId, CancellationToken, Task<AwayEnd>> leave,
  Func<int, PlayerId, CancellationToken, Task> comeBack, CancellationToken stopping) : IDocumentSessionListener
{
  // Past this many seats remembered, those whose player went away long ago are dropped.
  private const int Prune = 1024;
  private static readonly TimeSpan Memory = TimeSpan.FromHours(1);

  private readonly Lock _counting = new();
  private readonly Dictionary<string, SeatKey> _pages = [];
  private readonly Dictionary<SeatKey, SeatPages> _seats = [];

  /// <summary>Whether <paramref name="connection"/> has spoken for this seat before, so its token has been checked.</summary>
  public bool Knows(string connection, int gameId, PlayerId player)
  {
    lock (_counting)
      return _pages.TryGetValue(connection, out var seat) && seat == new SeatKey(gameId, player);
  }

  /// <summary>
  /// The page on <paramref name="connection"/> is on screen, or is not. Done once a seat left meanwhile is its player's again, so
  /// that what the page reads next has their cards.
  /// </summary>
  public Task Show(string connection, int gameId, PlayerId player, bool shown)
  {
    var key = new SeatKey(gameId, player);
    var back = false;
    lock (_counting)
    {
      if (_pages.TryGetValue(connection, out var before) && before != key)
        Close(connection);
      _pages[connection] = key;
      if (!_seats.TryGetValue(key, out var seat))
      {
        if (_seats.Count >= Prune)
          DropLongGone();
        _seats[key] = seat = new SeatPages();
      }

      seat.Open.Add(connection);
      if (shown)
      {
        seat.OnScreen.Add(connection);
        seat.Back();
        back = seat.TakeBack();
      }
      else
      {
        seat.OnScreen.Remove(connection);
        StartCounting(key, seat);
      }
    }
    return back ? comeBack(gameId, player, stopping) : Task.CompletedTask;
  }

  /// <summary>The connection ended: its page is closed, or can no longer be reached.</summary>
  public void Closed(string connection)
  {
    lock (_counting)
      Close(connection);
  }

  public Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token) => Task.CompletedTask;

  /// <summary>A game may have just started: whoever went away in its lobby has the whole time again from now.</summary>
  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token)
  {
    foreach (var e in commit.GetEvents())
      if (e.Data is (V1.PlayerReady or V1.BotSeated) && e.StreamKey is { } streamKey)
        Moved(streamKey);
    return Task.CompletedTask;
  }

  /// <summary>Something that can start the game <paramref name="streamKey"/> was stored.</summary>
  public void Moved(string streamKey)
  {
    lock (_counting)
      foreach (var (key, seat) in _seats.Where(s => GameId.StreamKeyFor(s.Key.GameId) == streamKey))
      {
        seat.Moved = true;
        CountAgainIfMoved(key, seat);
      }
  }

  private void Close(string connection)
  {
    if (!_pages.Remove(connection, out var key) || !_seats.TryGetValue(key, out var seat))
      return;
    seat.Open.Remove(connection);
    seat.OnScreen.Remove(connection);
    StartCounting(key, seat);
    ForgetIfDone(key, seat);
  }

  /// <summary>Starts the count of a seat with no page on screen, unless it runs or has run out already.</summary>
  private void StartCounting(SeatKey key, SeatPages seat)
  {
    if (seat.State != Away.No || seat.OnScreen.Count > 0 || stopping.IsCancellationRequested || time.Limit is not { } limit)
      return;
    seat.State = Away.Counting;
    seat.Moved = false;
    seat.Since = clock.GetUtcNow();
    _ = CountAsync(key, seat, ++seat.Count, limit);
  }

  private async Task CountAsync(SeatKey key, SeatPages seat, int count, TimeSpan limit)
  {
    await Task.Delay(limit, clock, CancellationToken.None).ConfigureAwait(false);
    lock (_counting)
      if (seat.Count != count)
        return;   // a page was back on screen meanwhile
    if (stopping.IsCancellationRequested)
      return;

    var end = await leave(key.GameId, key.Player, stopping).ConfigureAwait(false);
    lock (_counting)
    {
      seat.LeftHere |= end == AwayEnd.Left;
      if (seat.Count == count)
      {
        seat.State = end == AwayEnd.InTheLobby ? Away.InTheLobby : Away.Over;
        CountAgainIfMoved(key, seat);
        ForgetIfDone(key, seat);
        return;
      }
      if (seat.OnScreen.Count == 0 || !seat.TakeBack())
        return;
    }
    await comeBack(key.GameId, key.Player, stopping).ConfigureAwait(false);   // back on screen while the leaving was being stored
  }

  /// <summary>
  /// The time ran out in a lobby whose game may have started since: also when it did just as the seat was looked up, before
  /// the answer was in.
  /// </summary>
  private void CountAgainIfMoved(SeatKey key, SeatPages seat)
  {
    if (seat is not { State: Away.InTheLobby, Moved: true })
      return;
    seat.State = Away.No;
    StartCounting(key, seat);
  }

  /// <summary>Forgets a seat with no page open, nothing left to count and nothing to give back.</summary>
  private void ForgetIfDone(SeatKey key, SeatPages seat)
  {
    if (seat is { Open.Count: 0, LeftHere: false, State: Away.No or Away.Over })
      _seats.Remove(key);
  }

  private void DropLongGone()
  {
    var now = clock.GetUtcNow();
    foreach (var (key, seat) in _seats)
      if (seat is { Open.Count: 0, State: Away.InTheLobby or Away.Over } && now - seat.Since >= Memory)
        _seats.Remove(key);
  }

  private readonly record struct SeatKey(int GameId, PlayerId Player);

  private enum Away
  {
    No,
    Counting,
    InTheLobby,
    Over,
  }

  /// <summary>One seat's pages: every connection that spoke for it, those on screen, and the count while none is.</summary>
  private sealed class SeatPages
  {
    public HashSet<string> Open { get; } = [];
    public HashSet<string> OnScreen { get; } = [];
    public Away State { get; set; }
    public DateTimeOffset Since { get; set; }

    /// <summary>Someone got ready, or a bot sat down, since this count began: the game may have started.</summary>
    public bool Moved { get; set; }

    /// <summary>The seat was left here, and its player has not been back since.</summary>
    public bool LeftHere { get; set; }

    /// <summary>Which count this is: a count that finds a later number here is over.</summary>
    public int Count { get; set; }

    public void Back()
    {
      State = Away.No;
      Count++;
    }

    /// <summary>Whether there is a seat to give back; asked once.</summary>
    public bool TakeBack()
    {
      var left = LeftHere;
      LeftHere = false;
      return left;
    }
  }
}
