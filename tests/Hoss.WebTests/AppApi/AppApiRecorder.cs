using System.Net;
using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.FeedbackInbox;
using Hoss.Features.GetGame;
using Hoss.Features.LeaveGame;
using Hoss.Features.Lessons;
using Hoss.Features.PlayWithBots;
using Hoss.Features.QuickReactions;
using Hoss.Features.SummaryReady;
using Hoss.Features.Rematch;
using Hoss.Features.JoinGame;
using Hoss.Features.GetAppVersion;
using Hoss.Features.GetFeatures;
using Hoss.Features.SubmitFeedback;
using Hoss.Features.Usage;
using Hoss.Ui;

namespace Hoss.WebTests.AppApi;

/// <summary>
/// Writes the app's side of the contract from the code itself: drives every API call of <see cref="Callers"/> (the
/// classes of <c>Hoss.Ui</c> that talk to the server, in the website and in the iOS app alike) against a recording
/// handler, and keeps one entry per distinct request shape. Route values become <c>{gameId}</c>/<c>{playerId}</c>; a body
/// is described from the request record the call serializes (<see cref="JsonShape"/>).
/// </summary>
public static class AppApiRecorder
{
  private const int Game = 4711;
  private const int Player = 3;

  /// <summary>The calls that only compose others (they send nothing of their own).</summary>
  public static readonly IReadOnlySet<string> Composites = new HashSet<string>
  {
    nameof(GameSession.PlayWithFriendsAsync),
    nameof(GameSession.OnPushAsync),   // a re-read (RefreshAsync) or nothing at all: the push's view is applied (#405)
  };

  /// <summary>The classes that call the API: each sends through the visit's one <see cref="VisitClient"/>.</summary>
  public static readonly IReadOnlyList<Type> Callers = [typeof(GameSession), typeof(VisitUsage), typeof(FeedbackClient), typeof(ServerSettingsClient)];

  public static async Task<AppApiContract> RecordAsync()
  {
    var handler = new Recorder();
    using var http = new HttpClient(handler) { BaseAddress = new Uri("http://app.test/") };
    var client = new VisitClient(http);
    var session = new GameSession(client) { Name = "Ana" };
    var usage = new VisitUsage(client);
    var feedback = new FeedbackClient(client);
    var settings = new ServerSettingsClient(client);

    // Not seated yet: the landing page (the iOS app reads the flags at launch).
    await handler.As(nameof(ServerSettingsClient.ReadFeaturesAsync), () => settings.ReadFeaturesAsync());
    await handler.As(nameof(ServerSettingsClient.ReadAppVersionAsync), () => settings.ReadAppVersionAsync());
    await handler.As(nameof(FeedbackClient.SendFeedbackAsync), () => feedback.SendFeedbackAsync(new SubmitFeedback("Nice")));
    await handler.As(nameof(VisitUsage.SendUsageAsync), () => usage.SendUsageAsync(UsageEvent.LearnStarted));
    await handler.As(nameof(VisitUsage.SendUsageOnceAsync), () => usage.SendUsageOnceAsync(UsageEvent.JoinByCode));
    await handler.As(nameof(VisitUsage.SeeFlagsAsync),
      () => usage.SeeFlagsAsync(new Dictionary<string, bool> { [HossFeatures.LearnMode] = true }));
    await handler.As(nameof(FeedbackClient.ReadFeedbackInboxAsync), () => feedback.ReadFeedbackInboxAsync("key", 1, null));
    await handler.As(nameof(FeedbackClient.ReadFeedbackInboxAsync), () => feedback.ReadFeedbackInboxAsync("key", 1, FeedbackCategory.Bug));
    await handler.As(nameof(GameSession.CreateGameAsync), () => session.CreateGameAsync());
    await handler.As(nameof(GameSession.GameExistsAsync), () => session.GameExistsAsync(Game));
    await handler.As(nameof(GameSession.LoadAsync), () => session.LoadAsync(Game, playerId: null));
    await handler.As(nameof(GameSession.JoinAsync), () => session.JoinAsync(Team.NorthSouth));
    await handler.As(nameof(GameSession.PlayWithBotsAsync), () => session.PlayWithBotsAsync(BotLevel.Medium));
    await handler.As(nameof(GameSession.LearnToPlayAsync), () => session.LearnToPlayAsync());

    // Seated, with the seat's token.
    await handler.As(nameof(GameSession.LoadAsync), () => session.LoadAsync(Game, Player, Recorder.Token));
    await handler.As(nameof(GameSession.RefreshAsync), () => session.RefreshAsync());
    session.WantsAdvice = true;   // Guided mode or LEARN TO PLAY: the reads ask for the advice
    await handler.As(nameof(GameSession.RefreshAsync), () => session.RefreshAsync());
    session.WantsAdvice = false;
    await handler.As(nameof(GameSession.PeekAsync), () => session.PeekAsync(Game, Player, Recorder.Token));
    await handler.As(nameof(GameSession.AddBotAsync), () => session.AddBotAsync(Team.EastWest, BotLevel.Medium));
    await handler.As(nameof(GameSession.ChangeBotLevelAsync), () => session.ChangeBotLevelAsync(1, BotLevel.Easy));
    await handler.As(nameof(GameSession.ReadyAsync), () => session.ReadyAsync());
    await handler.As(nameof(GameSession.DealAsync), () => session.DealAsync());
    await handler.As(nameof(GameSession.PlaceBidAsync), () => session.PlaceBidAsync(Bid.Three));
    await handler.As(nameof(GameSession.SelectTrumpAsync), () => session.SelectTrumpAsync(Suit.Spades));
    await handler.As(nameof(GameSession.AskPartnerCardAsync),
      () => session.AskPartnerCardAsync(new PartnerAsk(PartnerCardRequest.BestOf, Suit.Hearts), Card.Parse("9C")));
    await handler.As(nameof(GameSession.GivePartnerCardAsync), () => session.GivePartnerCardAsync(Card.Parse("JS")));
    await handler.As(nameof(GameSession.PlayCardAsync), () => session.PlayCardAsync(Card.Parse("AS")));
    await handler.As(nameof(GameSession.LeaveAsync), () => session.LeaveAsync());
    await handler.As(nameof(GameSession.ReplaceWithBotAsync), () => session.ReplaceWithBotAsync(2, BotLevel.Easy));
    await handler.As(nameof(GameSession.ReturnToSeatAsync), () => session.ReturnToSeatAsync());
    await handler.As(nameof(GameSession.RematchAsync), () => session.RematchAsync());

    return new AppApiContract(null, handler.Shapes(), new AppHub("/" + GameHubClient.HubPath, [new HubCall(GameHubClient.JoinMethod, ["integer"]), new HubCall(GameHubClient.ReactMethod, ["integer", "integer", "string?", "string"]), new HubCall(GameHubClient.HoldForLessonMethod, ["integer", "integer", "string?", "boolean"]), new HubCall(GameHubClient.DismissHandSummaryMethod, ["integer", "integer", "string?", "integer"]), new HubCall(GameHubClient.PageShownMethod, ["integer", "integer", "string?", "boolean"])]),
      [.. ReadTypes.Select(r => new AppRead(r.From, JsonShape.TreeOf(r.Type)))]);
  }

  /// <summary>
  /// Every reply and push the app deserializes, and the type it reads it into: the <c>ReadFromJsonAsync&lt;T&gt;</c> of
  /// <see cref="Callers"/>, the <c>On&lt;T&gt;</c> and <c>InvokeAsync&lt;T&gt;</c> of <see cref="GameHubClient"/>.
  /// <c>AppApiContractShould</c> scans <c>src/Hoss.Ui</c> so a new one is not missed.
  /// </summary>
  public static readonly IReadOnlyList<(string From, Type Type)> ReadTypes =
  [
    ("POST /api/games", typeof(CreateGameResponse)),
    ("POST /api/games/{gameId}/players", typeof(JoinGameResponse)),
    ("POST " + PlayWithBots.Route, typeof(JoinGameResponse)),
    ("GET /api/games/{gameId}", typeof(GameResponse)),
    ("POST /api/games/{gameId}/players/{playerId}/rematch", typeof(RematchResponse)),
    ("GET /api/feedback", typeof(FeedbackInboxResponse)),
    ("GET " + HossFeatures.Route, typeof(Dictionary<string, bool>)),
    ("GET " + AppVersionPolicy.Route, typeof(AppVersionPolicy)),
    ("problem", ProblemType),
    ("push GameChanged", typeof(GameResponse)),
    ("push " + QuickReactions.ReactedMethod, typeof(ReactionSent)),
    ("hub " + GameHubClient.ReactMethod, typeof(ReactOutcome)),
    ("hub " + GameHubClient.HoldForLessonMethod, typeof(LessonHoldOutcome)),
    ("push " + SummaryReady.ReadyMethod, typeof(SummaryReadyNotice)),
    ("hub " + GameHubClient.DismissHandSummaryMethod, typeof(SummaryDismissOutcome)),
    ("hub " + GameHubClient.PageShownMethod, typeof(PageShownOutcome)),
  ];

  /// <summary>The record <see cref="GameSession"/> reads an error's ProblemDetails into (private to it).</summary>
  public static Type ProblemType =>
    typeof(GameSession).GetNestedType("Problem", System.Reflection.BindingFlags.NonPublic)
    ?? throw new InvalidOperationException("GameSession reads an error into its nested Problem record.");

  /// <summary>The calls <see cref="RecordAsync"/> must drive: every public method of <see cref="Callers"/> returning a task.</summary>
  public static IEnumerable<string> ApiCalls() =>
    Callers.SelectMany(caller => caller.GetMethods().Where(m => m.DeclaringType == caller))
      .Where(m => typeof(Task).IsAssignableFrom(m.ReturnType) && !Composites.Contains(m.Name))
      .Select(m => m.Name)
      .Distinct();

  private sealed class Recorder : HttpMessageHandler
  {
    public const string Token = "seat-token";

    private readonly List<(string Call, AppRequest Request)> _sent = [];
    private string _call = "";

    public async Task As(string call, Func<Task> act)
    {
      _call = call;
      await act();
    }

    public IReadOnlyList<AppRequest> Shapes() =>
    [
      .. _sent
        .GroupBy(s => Key(s.Request))
        .Select(g => g.First().Request with { Calls = [.. g.Select(s => s.Call).Distinct().Order(StringComparer.Ordinal)] })
        .OrderBy(r => r.Route, StringComparer.Ordinal).ThenBy(r => r.Method, StringComparer.Ordinal).ThenBy(Key, StringComparer.Ordinal),
    ];

    private static string Key(AppRequest r) =>
      $"{r.Method} {r.Route} ?{string.Join("&", r.Query)} [{string.Join(",", r.Headers)}] {(r.Body is null ? "-" : string.Join(",", r.Body.Select(f => $"{f.Key}:{f.Value}")))}";

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      var uri = request.RequestUri!;
      var route = "/" + string.Join("/", uri.AbsolutePath.Trim('/').Split('/').Select(s => s switch
      {
        "4711" => "{gameId}",
        "3" => "{playerId}",
        _ => s,
      }));
      var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=')[0]).Order(StringComparer.Ordinal);
      var headers = request.Headers.Select(h => h.Key).Order(StringComparer.Ordinal);
      var body = request.Content is JsonContent json ? JsonShape.FieldsOf(json.ObjectType!) : null;
      _sent.Add((_call, new AppRequest([], request.Method.Method, route, [.. query], [.. headers], body)));
      return Task.FromResult(Reply(request.Method, route));
    }

    private static HttpResponseMessage Reply(HttpMethod method, string route) => (method.Method, route) switch
    {
      // Reads answer 404: the calls only need to be sent, and a 404 leaves the session as it was.
      ("GET", _) => new HttpResponseMessage(HttpStatusCode.NotFound),
      ("POST", "/api/games") => Ok(new CreateGameResponse(Game)),
      ("POST", "/api/games/{gameId}/players") => Ok(new JoinGameResponse(Game, Player, Team.NorthSouth, 1, Token)),
      ("POST", PlayWithBots.Route) => Ok(new JoinGameResponse(Game, Player, Team.NorthSouth, 0, Token)),
      _ => Ok(new { }),
    };

    private static HttpResponseMessage Ok(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
  }
}
