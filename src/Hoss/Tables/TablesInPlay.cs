using System.Globalization;
using Hoss.Domain;
using Polecat;
using Polecat.Services;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tables;

/// <summary>What became of a new table at the door.</summary>
public enum TableOpening
{
  Opened,

  /// <summary>A bot table was turned away while a table with friends would still be let in.</summary>
  BotsFull,

  /// <summary>No new table of any kind for now.</summary>
  AllFull,
}

/// <summary>
/// The tables in play, counted in memory (docs/table-limits.md; one app copy, ADR 0006). A Polecat session listener hears every
/// committed change to a game, a request's or a bot's, so the count costs no database call. A table counts from its start until its
/// game is won, its last person leaves, or nothing has changed there for <see cref="IdleAfter"/>; it counts again as soon as
/// it changes again. <see cref="TryOpen"/> checks the limit and takes the place in one step, before the new game is stored, so
/// starts at the same moment never pass the limit. After a restart <see cref="TablesRestore"/> puts back the stored ones.
/// </summary>
public sealed class TablesInPlay(TimeProvider clock) : IDocumentSessionListener
{
  /// <summary>
  /// How long a table nobody touches keeps its place: an abandoned one costs the server nothing, and one that is only
  /// thinking carries on whatever the count says.
  /// </summary>
  public static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(5);

  /// <summary>How long a place is held for a start that was let in but has not been stored: one that failed gives it back.</summary>
  public static readonly TimeSpan StartingFor = TimeSpan.FromSeconds(30);

  private const string StreamPrefix = "hoss-";

  private readonly Lock _counting = new();
  private readonly Dictionary<int, Table> _tables = [];

  public TimeProvider Clock => clock;

  /// <summary>The tables in play now.</summary>
  public int Count
  {
    get
    {
      lock (_counting)
        return CountNow();
    }
  }

  /// <summary>
  /// Takes a place for the new <paramref name="game"/>, or takes none and says which tables are full, judged by the same count
  /// (<paramref name="limits"/>: 0 is no limit).
  /// </summary>
  public TableOpening TryOpen(GameId game, TableKind kind, TableLimits limits)
  {
    lock (_counting)
    {
      var inPlay = CountNow();
      if (!HasRoom(limits.For(kind)))
        return HasRoom(limits.Friends) ? TableOpening.BotsFull : TableOpening.AllFull;
      TableOf(game.Value).HoldUntil(clock.GetUtcNow() + StartingFor);
      return TableOpening.Opened;

      bool HasRoom(int limit) => limit == 0 || inPlay < limit;
    }
  }

  /// <summary>Counts a committed event of the stream <paramref name="streamKey"/>; streams that are no game are ignored.</summary>
  public void Saw(string streamKey, object data)
  {
    // RematchStarted lands on a game already won; the rematch itself is a stream of its own.
    if (data is V1.RematchStarted || !streamKey.StartsWith(StreamPrefix, StringComparison.Ordinal)
        || !int.TryParse(streamKey.AsSpan(StreamPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var game))
      return;

    lock (_counting)
    {
      var table = TableOf(game);
      table.HoldUntil(clock.GetUtcNow() + IdleAfter);
      switch (data)
      {
        case V1.PlayerJoined joined:
          table.Sit(joined.Seat);
          break;
        case V2.PlayerJoinedV2 joined:
          table.Sit(joined.Seat);
          break;
        case V1.PlayerReturned returned:
          table.Sit(returned.Seat);
          break;
        case V1.PlayerLeft left:
          table.Leave(left.Seat);
          break;
        case V1.GameWon:
          table.Won = true;
          break;
      }
    }
  }

  /// <summary>Counts a stored <paramref name="game"/> after a restart, with the people seated there; twice is once.</summary>
  public void Restore(HossGame game)
  {
    lock (_counting)
    {
      var table = TableOf(game.GameId.Value);
      table.HoldUntil(clock.GetUtcNow() + IdleAfter);
      table.Won |= game.Stage == GameStage.Finished;
      foreach (var player in game.Players.Where(p => p.IsPerson))
        table.Sit(player.Seat);
      table.Deserted = game.Players.Any(p => p.Left) && !game.Players.Any(p => p.IsPerson);
    }
  }

  public Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token) => Task.CompletedTask;

  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token)
  {
    foreach (var e in commit.GetEvents())
      if (e.StreamKey is { } streamKey)
        Saw(streamKey, e.Data);
    return Task.CompletedTask;
  }

  private int CountNow()
  {
    var now = clock.GetUtcNow();
    return _tables.Values.Count(t => t.IsInPlay(now));
  }

  /// <summary>The table's entry; a new one first drops the entries nobody touched lately, so the list stays as short as the play.</summary>
  private Table TableOf(int game)
  {
    if (_tables.TryGetValue(game, out var known))
      return known;

    var now = clock.GetUtcNow();
    foreach (var (quiet, table) in _tables)
      if (table.IsQuiet(now))
        _tables.Remove(quiet);
    return _tables[game] = new Table();
  }

  private sealed class Table
  {
    private readonly HashSet<Seat> _people = [];
    private DateTimeOffset _until;

    public bool Won { get; set; }

    /// <summary>Everybody left: the bots may play on to the first empty seat, then nothing happens there.</summary>
    public bool Deserted { get; set; }

    public bool IsQuiet(DateTimeOffset now) => now >= _until;

    public bool IsInPlay(DateTimeOffset now) => !Won && !Deserted && !IsQuiet(now);

    public void HoldUntil(DateTimeOffset until) => _until = until > _until ? until : _until;

    public void Sit(Seat seat)
    {
      _people.Add(seat);
      Deserted = false;
    }

    /// <summary>Someone left. A table whose people are not known (first heard of just now) keeps its place.</summary>
    public void Leave(Seat seat) => Deserted |= _people.Remove(seat) && _people.Count == 0;
  }
}
