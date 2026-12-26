using System.Net;
using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.AddBot;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.CreateGame;
using Hoss.Features.DealHand;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GetAppVersion;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.GivePartnerCard;
using Hoss.Features.JoinGame;
using Hoss.Features.PlayWithBots;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.Rematch;
using Hoss.Features.ReplaceWithBot;
using Hoss.Features.SelectTrump;
using Hoss.Features.SubmitFeedback;
using Hoss.Features.Usage;
using Hoss.Ui.Text;

namespace Hoss.Ui;

/// <summary>
/// The UI's state and its calls to the API, one per circuit (scoped). Pages read the properties and
/// re-render on <see cref="Changed"/>; every call ends by re-reading the game, so the view always shows
/// the server's snapshot. The HTTP calls use the slices' own request/response records.
/// Two races are handled here, once for every page: re-reads that finish out of order (a view older than the one
/// shown is dropped, by <see cref="GameResponse.Version"/>), and a command that loses to another command on the same
/// game (409: nothing was written, so after a short pause it is re-read and sent again, see <see cref="SendAsync"/>).
/// A dropped connection never escapes to the page (#97): a command whose answer never came says so in <see cref="Error"/>
/// and the re-read after it shows whether it was applied; a read that can't reach the app keeps the table shown.
/// </summary>
public sealed class GameSession(HttpClient http, TimeProvider? clock = null)
{
  private readonly TimeProvider _clock = clock ?? TimeProvider.System;

  /// <summary>
  /// This visit's random id (<see cref="Visit"/>): made with the session, so new for each page load (a circuit) or app
  /// launch, never derived from anything about the player and never stored. Every call sends it in <see cref="Visit.Header"/>.
  /// </summary>
  public Guid VisitId { get; } = Stamp(http);

  /// <summary>Sends <paramref name="device"/> (<see cref="Device"/>) with every call from now on (<c>Layout/VisitKeeper</c>).</summary>
  public void UseDevice(Guid device)
  {
    http.DefaultRequestHeaders.Remove(Device.Header);
    http.DefaultRequestHeaders.Add(Device.Header, device.ToString());
  }

  private static Guid Stamp(HttpClient http)
  {
    var visit = Guid.NewGuid();
    http.DefaultRequestHeaders.Remove(Visit.Header);
    http.DefaultRequestHeaders.Add(Visit.Header, visit.ToString());
    return visit;
  }

  /// <summary>
  /// Reports a usage event of this visit (<c>POST api/usage</c>, docs/telemetry.md): one name from the fixed list, the flag
  /// for a flag seen. Returns whether the server took it; a failure never reaches the page (nothing depends on it).
  /// </summary>
  public async Task<bool> SendUsageAsync(UsageEvent usage, string? flag = null, CancellationToken ct = default)
  {
    try
    {
      using var response = await http.PostAsJsonAsync(SendUsage.Route.TrimStart('/'), new SendUsage(VisitId, usage, flag), ct);
      return response.IsSuccessStatusCode;
    }
    catch (Exception e) when (Dropped(e))
    {
      return false;
    }
  }

  private readonly HashSet<UsageEvent> _sentOnce = [];

  /// <summary>Reports <paramref name="usage"/> once this visit: a second call sends nothing.</summary>
  public Task SendUsageOnceAsync(UsageEvent usage)
  {
    lock (_sentOnce)
    {
      if (!_sentOnce.Add(usage))
        return Task.CompletedTask;
    }

    return SendUsageAsync(usage);
  }

  /// <summary>The page this visit opened on (its path, no query), set once by <see cref="Arrive"/>.</summary>
  private string? _firstPage;

  /// <summary>Notes the page the visit opened on (<c>Layout/VisitKeeper</c>); later pages change nothing.</summary>
  public void Arrive(string path) => _firstPage ??= PathOf(path);

  /// <summary>Whether this visit opened on <paramref name="path"/> (an invite link's lobby, say), query aside.</summary>
  public bool ArrivedAt(string path) => _firstPage is { } first && first == PathOf(path);

  private static string PathOf(string path) => path.Split('?', '#')[0].Trim('/');

  private readonly Dictionary<string, bool> _flagsSeen = [];

  /// <summary>
  /// Reports which feature flags this visit sees (<see cref="UsageEvent.FlagOn"/> / <see cref="UsageEvent.FlagOff"/>), each
  /// once a visit, and again only if it is switched while the visit lasts.
  /// </summary>
  public async Task SeeFlagsAsync(IReadOnlyDictionary<string, bool> flags, CancellationToken ct = default)
  {
    foreach (var (name, on) in flags)
    {
      lock (_flagsSeen)
      {
        if (_flagsSeen.TryGetValue(name, out var seen) && seen == on)
          continue;
        _flagsSeen[name] = on;
      }

      await SendUsageAsync(on ? UsageEvent.FlagOn : UsageEvent.FlagOff, name, ct);
    }
  }

  /// <summary>The name typed on the landing page, carried to the lobby.</summary>
  public string Name { get; set; } = "";

  public int? GameId { get; private set; }

  /// <summary>This browser's player, once seated.</summary>
  public int? PlayerId { get; private set; }

  /// <summary>
  /// The seat's secret from the join (docs/decisions/0005-seat-tokens.md); null for a seat taken before seat tokens.
  /// Every call sends it (<see cref="UseSeat"/>).
  /// </summary>
  public string? Token { get; private set; }

  private int? _justStartedGameId;

  /// <summary>Marks <paramref name="gameId"/> as just started from the lobby or landing page, for the pairing reveal at game start.</summary>
  public void MarkJustStarted(int gameId) => _justStartedGameId = gameId;

  /// <summary>Returns true once if <paramref name="gameId"/> was just started by this session.</summary>
  public bool ConsumeJustStarted(int gameId)
  {
    if (_justStartedGameId != gameId)
      return false;
    _justStartedGameId = null;
    return true;
  }

  public GameResponse? Game { get; private set; }

  /// <summary>The last failure, worded for the player in English; cleared when the next command (or load) starts.</summary>
  public string? Error
  {
    get => _problem?.Invoke(Words.English.Errors);
    private set
    {
      _problem = value is null ? null : _ => value;
      Full = FullTables.None;
    }
  }

  /// <summary>
  /// Which tables were full when the last call was a new table turned away (docs/table-limits.md): the landing page says so
  /// and offers a way on. Cleared with <see cref="Error"/>.
  /// </summary>
  public FullTables Full { get; private set; }

  /// <summary>The last failure in <paramref name="words"/>' language (the page's), or null.</summary>
  public string? ErrorIn(Words words) => _problem?.Invoke(words.Errors);

  /// <summary>The last failure, to be worded in the page's language (<see cref="ErrorIn"/>).</summary>
  private Func<ErrorWords, string>? _problem;

  /// <summary>The <see cref="Error"/> of a command whose answer never arrived: it may have been applied, and the re-read shows it.</summary>
  public const string AnswerLost = "The connection dropped before the answer came. The table shows where things stand.";

  /// <summary>The <see cref="Error"/> of a read that couldn't reach the app; the next read that gets through clears it.</summary>
  public const string Unreachable = "Can't reach the table right now. Check your connection.";

  /// <summary>The status this session gives a call that got no response at all (the connection dropped).</summary>
  private const HttpStatusCode NoAnswer = 0;

  public PlayerView? Me => Game?.Players.FirstOrDefault(p => p.PlayerId == PlayerId);

  public event Action? Changed;

  /// <summary>Opens a lobby and returns its code. A code collision is a 409; try a fresh code.</summary>
  public async Task<int?> CreateGameAsync(CancellationToken ct = default)
  {
    Error = null;
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await AnswerOf(() => http.PostAsync("api/games", content: null, ct));
      if (response.StatusCode == HttpStatusCode.Conflict)
        continue;
      // No answer: nothing to show yet, so say the server can't be reached (a game it did create is simply never used).
      if (response.StatusCode == NoAnswer)
        return Fail(w => w.Unreachable);
      if (!await Succeeded(response, ct))
        return null;
      return (await response.Content.ReadFromJsonAsync<CreateGameResponse>(ct))!.GameId;
    }

    return Fail(w => w.CreateFailed);
  }

  /// <summary>
  /// PLAY WITH FRIENDS: opens a game and seats <see cref="Name"/> on North-South (the first player's team means
  /// nothing yet, so it isn't asked). Returns the game code, or null with <see cref="Error"/> set.
  /// </summary>
  public async Task<int?> PlayWithFriendsAsync(CancellationToken ct = default)
  {
    if (NameTurnedDown())
      return null;
    if (await CreateGameAsync(ct) is not { } gameId)
      return null;

    GameId = gameId;
    PlayerId = null;
    Game = null;
    return await JoinAsync(Team.NorthSouth, ct) is null ? null : gameId;
  }

  /// <summary>
  /// One tap to a table of bots: the server opens a game, seats <see cref="Name"/> on North-South, a <paramref name="level"/>
  /// bot as partner and two on East-West, and readies up, in one call (<c>POST /api/games/with-bots</c>, all or nothing).
  /// Returns the game code, or null with <see cref="Error"/> set.
  /// </summary>
  public Task<int?> PlayWithBotsAsync(BotLevel level, CancellationToken ct = default) =>
    BotTableAsync(new PlayWithBots(Name, level, Team.NorthSouth), ct);

  /// <summary>
  /// LEARN TO PLAY's table, set up by the server (<c>learn: true</c>): Easy bots, the learner on East-West, so on seat 1,
  /// which deals the first hand and makes the lesson's first move theirs.
  /// </summary>
  public Task<int?> LearnToPlayAsync(CancellationToken ct = default) =>
    BotTableAsync(new PlayWithBots(Name, BotLevel.Easy, Team.EastWest, Learn: true), ct);

  private async Task<int?> BotTableAsync(PlayWithBots table, CancellationToken ct)
  {
    Error = null;
    if (NameTurnedDown())
      return null;
    for (var attempt = 0; attempt < 3; attempt++)
    {
      // 409: the server's random game code was taken, and nothing was written: ask again for a fresh one.
      using var response = await AnswerOf(() => http.PostAsJsonAsync(PlayWithBots.Route.TrimStart('/'), table, ct));
      if (response.StatusCode == HttpStatusCode.Conflict)
        continue;
      if (response.StatusCode == NoAnswer)
        return Fail(w => w.Unreachable);
      if (!await Succeeded(response, ct) || await response.Content.ReadFromJsonAsync<JoinGameResponse>(ct) is not { } joined)
        return null;

      GameId = joined.GameId;
      PlayerId = joined.PlayerId;
      Game = null;
      UseSeat(joined.SeatToken);
      await RefreshAsync(ct);
      return Error is null ? joined.GameId : null;
    }

    return Fail(w => w.CreateFailed);
  }

  /// <summary>
  /// Shows the game, as <paramref name="playerId"/> when this browser already sits there, proving it with
  /// <paramref name="token"/> (from <see cref="SeatMemory"/>). Without one, the token this session holds stays
  /// for the same player (a rematch keeps the seat's token) and is dropped for anyone else.
  /// </summary>
  public Task LoadAsync(int gameId, int? playerId, string? token = null, CancellationToken ct = default)
  {
    if (gameId != GameId)
      Game = null;
    if (token is not null || playerId != PlayerId)
      UseSeat(token);
    GameId = gameId;
    PlayerId = playerId;
    Error = null;
    return RefreshAsync(ct);
  }

  /// <summary>
  /// Whether the seat's reads ask for the server's advice on its move (<c>advice=true</c>): only in Guided mode or LEARN TO
  /// PLAY, which show it (docs/decisions/0010-server-sends-results.md). The table page sets it.
  /// </summary>
  public bool WantsAdvice { get; set; }

  /// <summary>
  /// Re-reads the game: after our own commands, and when the hub says it changed. Leaves a command's
  /// error showing; a failed re-read keeps the table shown and its error lasts until a re-read succeeds.
  /// </summary>
  public async Task RefreshAsync(CancellationToken ct = default)
  {
    if (GameId is not { } gameId)
      return;

    var url = PlayerId is { } me ? $"api/games/{gameId}?playerId={me}{(WantsAdvice ? "&advice=true" : "")}" : $"api/games/{gameId}";
    using var response = await AnswerOf(() => http.GetAsync(url, ct));
    if (response.StatusCode == NoAnswer)
    {
      if (Error is null or Unreachable)
        Fail(w => w.Unreachable);   // a command's error (its answer lost, say) stays: it says more
      return;
    }

    if (Error == Unreachable)
      Error = null;
    if (response.StatusCode == HttpStatusCode.NotFound)
    {
      Game = null;
      Fail(w => w.NoSuchGame(gameId));
      return;
    }

    if (!await Succeeded(response, ct))
    {
      _readError = Error;   // a read that failed: the next good read takes its error away (#96)
      return;
    }

    if (Error is not null && Error == _readError)
      Error = null;
    _readError = null;
    if (await response.Content.ReadFromJsonAsync<GameResponse>(ct) is { } read && !IsOlderThanShown(read))
      Game = read;
    Notify();
  }

  /// <summary>
  /// Whether a <c>GameChanged</c> push's view is applied when it safely can be, instead of always re-reading (issue 405,
  /// docs/decisions/0011-apply-the-push.md). The table page sets it from the <c>PushPayload</c> flag; off, every push
  /// re-reads, as before.
  /// </summary>
  public bool ApplyPushes { get; set; }

  /// <summary>
  /// Answers a <c>GameChanged</c> push (issue 405). With <see cref="ApplyPushes"/> off it re-reads, as always. On, it applies
  /// <paramref name="pushed"/> (the public view, no viewer) over the shown view, keeping this seat's own cards, when
  /// nothing private can have changed (<see cref="CanApply"/>), skips a push no newer than the shown view, and otherwise
  /// re-reads. <paramref name="pushed"/> is null for a reconnect's catch-up, which always re-reads.
  /// </summary>
  public async Task<PushHandling> OnPushAsync(GameResponse? pushed, CancellationToken ct = default)
  {
    if (ApplyPushes && pushed is not null && !ReadErrorShowing && Game is { } shown && shown.GameId == pushed.GameId
      && pushed.GameId == GameId)
    {
      if (pushed.Version <= shown.Version)
        return PushHandling.Skipped;   // nothing newer than the table shown (#94's guard)

      if (CanApply(shown, pushed))
      {
        Game = pushed with
        {
          Hand = shown.Hand,
          ReceivedCard = shown.ReceivedCard,
          LegalPlays = [],
          NextPlays = SameTrick(shown, pushed) ? shown.NextPlays : [],
          LegalBids = [],
          Advice = null,
          TraceParent = null,
        };
        Notify();
        return PushHandling.Applied;
      }
    }

    await RefreshAsync(ct);
    return PushHandling.Reread;
  }

  /// <summary>
  /// A failed read's error is showing (it couldn't reach the table, or the read failed): only a read that gets through
  /// takes it away, so a push is answered with one rather than applied or skipped.
  /// </summary>
  private bool ReadErrorShowing => Error is { } error && (error == Unreachable || error == _readError);

  /// <summary>
  /// Whether <paramref name="pushed"/> can stand in for this seat's own read: same game and hand, this seat's card count
  /// and the partner ask unchanged, and not this seat's turn (only its own read carries LegalPlays, LegalBids and Advice),
  /// nor a trick just led that this seat has yet to play to (only its own read carries NextPlays; it holds for the trick).
  /// Never in the lobby, whose push carries no series (only a finished game's does), and never for the lone player or
  /// their partner before the lone hand's first trick is won: the partner's card changes the lone hand but not its count,
  /// so a missed push would leave the hand from before the swap.
  /// </summary>
  private bool CanApply(GameResponse shown, GameResponse pushed)
  {
    if (PlayerId is not { } me || shown.Players.FirstOrDefault(p => p.PlayerId == me) is not { } mine)
      return false;   // a spectator, or not seated yet: keep it simple and re-read
    var pushedMine = pushed.Players.FirstOrDefault(p => p.PlayerId == me);
    return pushedMine is { Left: false }
      && shown.Stage != GameStage.Lobby && pushed.Stage != GameStage.Lobby
      && pushed.HandNumber == shown.HandNumber
      && pushedMine.Seat == mine.Seat
      && pushedMine.Cards == shown.Hand.Count
      && pushed.PartnerAsk == shown.PartnerAsk
      && pushed.CurrentSeat != mine.Seat && !pushed.AskedSeats.Contains(mine.Seat)
      && (SameTrick(shown, pushed) || !StillToPlay(pushed, mine.Seat))
      && (!InTheLoneHand(shown, mine.Seat) && !InTheLoneHand(pushed, mine.Seat) || pushed.TricksTaken is { NorthSouth: > 0 } or { EastWest: > 0 });
  }

  /// <summary>Whether both views show the same trick, already led in both (of the same hand: a card is led once in it).</summary>
  private static bool SameTrick(GameResponse shown, GameResponse pushed) =>
    shown.CurrentTrick?.Plays is [var led, ..] && pushed.CurrentTrick?.Plays is [var now, ..] && led == now;

  /// <summary>Whether a card is led in <paramref name="view"/> and <paramref name="seat"/>, playing this hand, has yet to play to the trick.</summary>
  private static bool StillToPlay(GameResponse view, int seat) =>
    view.CurrentTrick is { Plays.Count: > 0 } trick && view.SittingOut != seat && trick.Plays.All(p => p.Seat != seat);

  /// <summary>Whether <paramref name="seat"/> plays alone in <paramref name="view"/>'s hand, or sits out as the lone player's partner.</summary>
  private static bool InTheLoneHand(GameResponse view, int seat) => view.LoneSeat == seat || view.SittingOut == seat;

  /// <summary>The error a failed re-read showed, unlike a command's, which a re-read leaves showing.</summary>
  private string? _readError;

  /// <summary>
  /// A reply that finished after a newer one (it would put the table back in time), or a reply for a game this session
  /// has left since the read was sent (the old game, answering after the page moved to its rematch: #94).
  /// </summary>
  private bool IsOlderThanShown(GameResponse read) =>
    read.GameId != GameId || Game is { } shown && shown.GameId == read.GameId && read.Version < shown.Version;

  /// <summary>
  /// Looks at a game as <paramref name="playerId"/> without showing it (nothing here changes): null when there is no
  /// such game. Any other failure throws <see cref="HttpRequestException"/>, since the game may still be going.
  /// </summary>
  public async Task<GameResponse?> PeekAsync(int gameId, int playerId, string? token, CancellationToken ct = default)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, $"api/games/{gameId}?playerId={playerId}");
    if (token is not null)
      request.Headers.Add(SeatToken.Header, token);
    using var response = await http.SendAsync(request, ct);
    if (response.StatusCode == HttpStatusCode.NotFound)
      return null;
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<GameResponse>(ct);
  }

  /// <summary>
  /// Whether game <paramref name="gameId"/> exists (the landing page's code field, before it opens the lobby), by the
  /// public read <c>GET api/games/{id}</c>: true or false, or null when the server can't say (unreachable, or failing).
  /// Nothing shown changes.
  /// </summary>
  public async Task<bool?> GameExistsAsync(int gameId, CancellationToken ct = default)
  {
    try
    {
      using var response = await http.GetAsync($"api/games/{gameId}", ct);
      return response.StatusCode == HttpStatusCode.NotFound ? false : response.IsSuccessStatusCode ? true : null;
    }
    catch (Exception e) when (Dropped(e))
    {
      return null;
    }
  }

  /// <summary>Sits down on <paramref name="team"/> under <see cref="Name"/>. Returns the new player id.</summary>
  public async Task<int?> JoinAsync(Team team, CancellationToken ct = default)
  {
    if (GameId is not { } gameId)
      return null;

    Error = null;
    if (NameTurnedDown())
      return null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players", new JoinGame(Name, team), ct), ct);
    if (await Succeeded(response, ct) && await response.Content.ReadFromJsonAsync<JoinGameResponse>(ct) is { } joined)
    {
      PlayerId = joined.PlayerId;
      UseSeat(joined.SeatToken);
    }

    await RefreshAsync(ct);
    return Error is null ? PlayerId : null;
  }

  /// <summary>
  /// Seats a <paramref name="level"/> bot on <paramref name="team"/>'s first free seat, from this browser's seat (only a
  /// seated person adds a bot). The bot is ready at once; this browser stays who it was. Returns whether the server seated it.
  /// </summary>
  public async Task<bool> AddBotAsync(Team team, BotLevel level, CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players/{me}/bots", new AddBotRequest(team, level), ct), ct);
    var seated = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return seated;
  }

  public async Task ReadyAsync(CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return;

    Error = null;
    using var response = await SendAsync(() => http.PostAsync($"api/games/{gameId}/players/{me}/ready", content: null, ct), ct);
    await Succeeded(response, ct);
    await RefreshAsync(ct);
  }

  /// <summary>The dealer deals the next hand.</summary>
  public async Task DealAsync(CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/hands", new DealHand(new PlayerId(me)), ct), ct);
    await Succeeded(response, ct);
    await RefreshAsync(ct);
  }

  /// <summary>Plays <paramref name="card"/> to the trick. Returns whether the server took it.</summary>
  public async Task<bool> PlayCardAsync(Card card, CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players/{me}/cards", new CardRequest(card), ct), ct);
    var played = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return played;
  }

  /// <summary>Places <paramref name="bid"/> on this player's turn. Returns whether the server took it.</summary>
  public async Task<bool> PlaceBidAsync(Bid bid, CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players/{me}/bids", new BidRequest(bid), ct), ct);
    var placed = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return placed;
  }

  /// <summary>The bid winner names <paramref name="suit"/> trump. Returns whether the server took it.</summary>
  public async Task<bool> SelectTrumpAsync(Suit suit, CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players/{me}/trump", new TrumpRequest(suit), ct), ct);
    var named = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return named;
  }

  /// <summary>
  /// The lone player's swap, in one move: <paramref name="ask"/> (best of a suit, best card, or skip) and, unless
  /// skipping, the card they give up. Returns whether the server took it.
  /// </summary>
  public async Task<bool> AskPartnerCardAsync(PartnerAsk ask, Card? discard, CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players/{me}/partner-card",
      new PartnerCardBody(ask.Request, ask.Suit, discard), ct), ct);
    var asked = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return asked;
  }

  /// <summary>The partner sitting out gives <paramref name="card"/> to the lone player. Returns whether the server took it.</summary>
  public async Task<bool> GivePartnerCardAsync(Card card, CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players/{me}/given-card", new GiveCardBody(card), ct), ct);
    var given = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return given;
  }

  /// <summary>
  /// The next game with the same table: starts it, or joins the one another player started. Returns its code.
  /// Two first presses at once: the slower gets a 409 and follows the game's <c>RematchGameId</c> instead.
  /// </summary>
  public async Task<int?> RematchAsync(CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return null;
    if (Game?.RematchGameId is { } started)
      return started;

    Error = null;
    using var response = await AnswerOf(() => http.PostAsync($"api/games/{gameId}/players/{me}/rematch", content: null, ct));
    if (response.StatusCode == HttpStatusCode.Conflict)
    {
      await RefreshAsync(ct);
      return Game?.RematchGameId ?? Fail(w => w.RematchFailed);
    }

    if (!await Succeeded(response, ct))
      return null;
    return (await response.Content.ReadFromJsonAsync<RematchResponse>(ct))!.RematchGameId;
  }

  /// <summary>This player leaves the game in play: their seat waits for a bot or for them. Returns whether the server took it.</summary>
  public Task<bool> LeaveAsync(CancellationToken ct = default) => PostAsync("leave", ct);

  /// <summary>This player comes back to the seat they left (a bot playing it steps out). Returns whether the server took it.</summary>
  public Task<bool> ReturnToSeatAsync(CancellationToken ct = default) => PostAsync("return", ct);

  /// <summary>Gives <paramref name="seat"/>, whose player left, to a <paramref name="level"/> bot. Returns whether the server took it.</summary>
  public async Task<bool> ReplaceWithBotAsync(int seat, BotLevel level, CancellationToken ct = default)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsJsonAsync($"api/games/{gameId}/players/{me}/replace-with-bot", new ReplaceWithBotRequest(seat, level), ct), ct);
    var replaced = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return replaced;
  }

  /// <summary>
  /// Sends the player's feedback (<c>POST api/feedback</c>). Returns whether the server stored it. A game's
  /// <see cref="Error"/> is left alone: the feedback form shows its own failure.
  /// </summary>
  public async Task<bool> SendFeedbackAsync(SubmitFeedback feedback, CancellationToken ct = default)
  {
    try
    {
      using var response = await http.PostAsJsonAsync("api/feedback", feedback with { VisitId = VisitId }, ct);
      return response.IsSuccessStatusCode;
    }
    catch (Exception e) when (Dropped(e))
    {
      return false;
    }
  }

  /// <summary>
  /// One page of the owner's feedback inbox (<c>GET api/feedback</c>), opened with <paramref name="key"/> in the
  /// <see cref="InboxKey.Header"/> header. Null for anything but a page of notes: a wrong key, an inbox that is off, no server.
  /// </summary>
  public async Task<FeedbackInboxResponse?> ReadFeedbackInboxAsync(string key, int page, FeedbackCategory? category, CancellationToken ct = default)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, category is { } only ? $"api/feedback?page={page}&category={only}" : $"api/feedback?page={page}");
    request.Headers.Add(InboxKey.Header, key);
    try
    {
      using var response = await http.SendAsync(request, ct);
      return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<FeedbackInboxResponse>(ct) : null;
    }
    catch (Exception e) when (Dropped(e))
    {
      return null;
    }
  }

  /// <summary>
  /// The server's feature flags (<c>GET api/features</c>, docs/feature-flags.md): what the iOS app reads at launch and
  /// on coming back to the foreground. Null when the server can't be reached or answers anything else.
  /// </summary>
  public async Task<IReadOnlyDictionary<string, bool>?> ReadFeaturesAsync(CancellationToken ct = default)
  {
    try
    {
      using var response = await http.GetAsync(HossFeatures.Route.TrimStart('/'), ct);
      return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<Dictionary<string, bool>>(ct) : null;
    }
    catch (Exception e) when (Dropped(e) || e is System.Text.Json.JsonException or NotSupportedException)
    {
      return null;
    }
  }

  /// <summary>
  /// The server's iOS app version thresholds (<c>GET api/app-version</c>, issue 363): what the iOS app reads at launch
  /// and on resume. Fails open (returns null) on network errors, timeouts, non-success status codes, or invalid JSON.
  /// </summary>
  public async Task<AppVersionPolicy?> ReadAppVersionAsync(CancellationToken ct = default)
  {
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
    timeout.CancelAfter(TimeSpan.FromSeconds(5));
    try
    {
      using var response = await http.GetAsync(AppVersionPolicy.Route.TrimStart('/'), timeout.Token);
      return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<AppVersionPolicy>(timeout.Token) : null;
    }
    catch (Exception e) when (Dropped(e) || e is OperationCanceledException or System.Text.Json.JsonException or NotSupportedException)
    {
      return null;
    }
  }

  /// <summary>A bodiless command of this player (<c>POST api/games/{id}/players/{me}/{action}</c>), then a re-read.</summary>
  private async Task<bool> PostAsync(string action, CancellationToken ct)
  {
    if (GameId is not { } gameId || PlayerId is not { } me)
      return false;

    Error = null;
    using var response = await SendAsync(() => http.PostAsync($"api/games/{gameId}/players/{me}/{action}", content: null, ct), ct);
    var done = await Succeeded(response, ct);
    await RefreshAsync(ct);
    return done;
  }

  /// <summary>The one place the seat's token goes on the wire: every call of this session sends it in its header.</summary>
  private void UseSeat(string? token)
  {
    Token = token;
    http.DefaultRequestHeaders.Remove(SeatToken.Header);
    if (token is not null)
      http.DefaultRequestHeaders.Add(SeatToken.Header, token);
  }

  /// <summary>How many more times a command that lost a race is sent (#95).</summary>
  internal const int ConflictRetries = 5;

  /// <summary>No retry starts once this long has passed since the command's first answer (#95, #96).</summary>
  internal static readonly TimeSpan ConflictBudget = TimeSpan.FromSeconds(2);

  /// <summary>
  /// Sends a command; when it loses a race with another command on the same game (409 Conflict: nothing was written),
  /// waits a short random pause (so writers that collided spread out), re-reads the game and sends it again: up to
  /// <see cref="ConflictRetries"/> more times, none starting later than <see cref="ConflictBudget"/> after the first 409. The decider judges each
  /// retry against the new state, so a move that is no longer allowed comes back as the usual 400. A 409 that outlasts
  /// the retries is left for <see cref="Succeeded"/>.
  /// </summary>
  private async Task<HttpResponseMessage> SendAsync(Func<Task<HttpResponseMessage>> send, CancellationToken ct)
  {
    var response = await AnswerOf(send);
    var started = _clock.GetUtcNow();   // from the first answer: a send that waited out a paused database still gets its retries (#96)
    for (var retry = 1; retry <= ConflictRetries && response.StatusCode == HttpStatusCode.Conflict
         && _clock.GetUtcNow() - started < ConflictBudget; retry++)
    {
      response.Dispose();
      await Task.Delay(TimeSpan.FromMilliseconds(Random.Shared.Next(10, 50 * retry)), _clock, ct);   // up to 750 ms in all
      await RefreshAsync(ct);
      response = await AnswerOf(send);
    }

    return response;
  }

  /// <summary>
  /// Whether a call got no answer because the connection dropped or the network let it hang until the client gave up
  /// (HttpClient's timeout, a <see cref="TaskCanceledException"/>: issue 332), rather than the caller cancelling it.
  /// </summary>
  private static bool Dropped(Exception e) =>
    e is HttpRequestException || (e is TaskCanceledException && e.InnerException is TimeoutException);

  /// <summary>
  /// The response to <paramref name="call"/>, or one with status <see cref="NoAnswer"/> when the connection dropped
  /// (the server may still have done the work), so no <see cref="HttpRequestException"/> reaches the page.
  /// </summary>
  private static async Task<HttpResponseMessage> AnswerOf(Func<Task<HttpResponseMessage>> call)
  {
    try
    {
      return await call();
    }
    catch (Exception e) when (Dropped(e))
    {
      return new HttpResponseMessage(NoAnswer);
    }
  }

  private async Task<bool> Succeeded(HttpResponseMessage response, CancellationToken ct)
  {
    if (response.IsSuccessStatusCode)
      return true;
    if (response.StatusCode == NoAnswer)
    {
      Fail(w => w.AnswerLost);
      return false;
    }

    if (response.StatusCode == HttpStatusCode.Conflict)
    {
      Fail(w => w.Conflict);
      return false;
    }

    var problem = response.Content.Headers.ContentType?.MediaType == "application/problem+json"
      ? await response.Content.ReadFromJsonAsync<Problem>(ct)
      : null;
    // The app's own words first (they stay in the app, for every language); a rule error's plain detail (a 400) only for a
    // title this build does not know (a rule added after it: docs/decisions/0010-server-sends-results.md).
    var detail = response.StatusCode == HttpStatusCode.BadRequest && !string.IsNullOrWhiteSpace(problem?.Detail) ? problem.Detail : null;
    var title = problem?.Title;
    var status = (int)response.StatusCode;
    Fail(w => w.ForTitle(title) ?? detail ?? w.Unknown(status), title switch
    {
      ProblemTitles.TablesFull => FullTables.All,
      ProblemTitles.BotTablesFull => FullTables.Bots,
      _ => FullTables.None,
    });
    return false;
  }

  /// <summary>
  /// The server's name rules (<see cref="PlayerName"/>), checked here first so a name too long or on the blocklist is
  /// worded at once and no game is opened for it. A missing name is left to the pages (they ask for it) and the server.
  /// </summary>
  private bool NameTurnedDown()
  {
    if (PlayerName.Check(PlayerName.Normalize(Name)) is not ({ } rule and (PlayerNameTooLong or PlayerNameNotAllowed)))
      return false;

    var title = rule.GetType().Name;
    Fail(w => w.ForTitle(title)!);
    return true;
  }

  private int? Fail(Func<ErrorWords, string> problem, FullTables full = FullTables.None)
  {
    _problem = problem;
    Full = full;
    Notify();
    return null;
  }

  private void Notify() => Changed?.Invoke();

  private sealed record Problem(string? Title, string? Detail);
}

/// <summary>Which tables were full as a new one was turned away: none, the bot tables only (friends still get in), or all.</summary>
public enum FullTables
{
  None,
  Bots,
  All,
}

/// <summary>What <see cref="GameSession.OnPushAsync"/> did with a push.</summary>
public enum PushHandling
{
  /// <summary>The push's public view was shown, with this seat's own cards kept.</summary>
  Applied,

  /// <summary>The push was no newer than the view shown: nothing changed.</summary>
  Skipped,

  /// <summary>The game was read again as this seat (the push was not applied).</summary>
  Reread,
}
