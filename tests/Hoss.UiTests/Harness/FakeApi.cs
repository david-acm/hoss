using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Features.GetGame;

namespace Hoss.UiTests.Harness;

/// <summary>
/// Stands in for the Hoss API at the HTTP boundary: tests script the replies and read back what the UI
/// sent. It holds no game rules — each reply is exactly what the test arranged.
/// </summary>
public sealed class FakeApi : HttpMessageHandler
{
  private readonly Dictionary<(HttpMethod, string), Func<HttpResponseMessage>> _replies = [];

  private readonly Dictionary<(HttpMethod, string), int> _conflicts = [];

  private List<TaskCompletionSource>? _heldReads;

  /// <summary>
  /// The game every <c>GET /api/games/{id}</c> returns; tests change it between calls. The server's results (the legal
  /// plays and bids, the winning seat) are filled in as the server would (<see cref="Served"/>) unless
  /// <see cref="ResultsAsGiven"/>; its <see cref="GameResponse.Advice"/> only to a read that asks (<c>?advice=true</c>).
  /// </summary>
  public GameResponse? Game { get; set; }

  /// <summary>Serve <see cref="Game"/> exactly as the test wrote it: the server's results are what it states, empty or not.</summary>
  public bool ResultsAsGiven { get; set; }

  public List<(HttpMethod Method, string PathAndQuery, string? Body)> Requests { get; } = [];

  /// <summary>The seat token (<c>X-Hoss-Seat</c>) each request carried, in request order; null when it sent none.</summary>
  public List<(HttpMethod Method, string PathAndQuery, string? Token)> SeatTokens { get; } = [];

  /// <summary>The feedback inbox key (<c>X-Hoss-Inbox-Key</c>) each request carried, in request order; null when it sent none.</summary>
  public List<(HttpMethod Method, string PathAndQuery, string? Key)> InboxKeys { get; } = [];

  /// <summary>The visit id (<c>X-Hoss-Visit</c>) each request carried, in request order; null when it sent none.</summary>
  public List<string?> Visits { get; } = [];

  /// <summary>The device id (<c>X-Hoss-Device</c>) each request carried, in request order; null when it sent none.</summary>
  public List<(HttpMethod Method, string PathAndQuery, string? Device)> Devices { get; } = [];

  /// <summary>The usage events (<c>POST /api/usage</c>) the UI reported, in order: (event, flag).</summary>
  public IReadOnlyList<(string? Event, string? Flag)> Usage =>
  [
    .. Requests.Where(r => r.Method == HttpMethod.Post && r.PathAndQuery == "/api/usage").Select(r =>
    {
      var body = JsonDocument.Parse(r.Body!).RootElement;
      return (body.GetProperty("event").GetString(),
        body.TryGetProperty("flag", out var flag) && flag.ValueKind == JsonValueKind.String ? flag.GetString() : null);
    }),
  ];

  public void Reply(HttpMethod method, string path, object body) =>
    _replies[(method, path)] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) };

  public void Reject(HttpMethod method, string path, string title, string? detail = null) =>
    _replies[(method, path)] = () => new HttpResponseMessage(HttpStatusCode.BadRequest)
    {
      Content = JsonContent.Create(new { status = 400, title, detail },
        mediaType: new System.Net.Http.Headers.MediaTypeHeaderValue("application/problem+json")),
    };

  public void Reply(HttpMethod method, string path, HttpStatusCode status) =>
    _replies[(method, path)] = () => new HttpResponseMessage(status);

  /// <summary>Requests to <paramref name="path"/> hang until the client gives up: the call ends as HttpClient's timeout does.</summary>
  public void TimesOut(HttpMethod method, string path) =>
    _replies[(method, path)] = () => throw new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout", new TimeoutException());

  /// <summary>Requests to <paramref name="path"/> never reach a server: the call throws, as when the network is down.</summary>
  public void Unreachable(HttpMethod method, string path) =>
    _replies[(method, path)] = () => throw new HttpRequestException("The server can't be reached.");

  /// <summary>
  /// The next <paramref name="times"/> requests to <paramref name="path"/> lose a race with another command:
  /// 409 Conflict, as Wolverine answers when the stream moved under them. Later ones get the usual reply.
  /// </summary>
  public void Conflict(HttpMethod method, string path, int times = 1) => _conflicts[(method, path)] = times;

  /// <summary>
  /// From now on every <c>GET /api/games/{id}</c> answers with the game as it was when the request arrived,
  /// but only once the test releases it with <see cref="ReleaseRead"/>: replies can then finish in any order.
  /// </summary>
  public void HoldReads() => _heldReads = [];

  private readonly System.Collections.Concurrent.ConcurrentDictionary<(HttpMethod, string), int> _sent = new();
  private readonly Dictionary<(HttpMethod, string), (int Nth, TaskCompletionSource Gate)> _arrivalHolds = [];

  /// <summary>How many reads have arrived since <see cref="HoldReads"/> (released or not).</summary>
  public int HeldReads => _heldReads?.Count ?? 0;

  /// <summary>Lets the <paramref name="index"/>th held read (0-based, in arrival order) answer.</summary>
  public void ReleaseRead(int index) => _heldReads![index].SetResult();

  /// <summary>
  /// Holds the <paramref name="nth"/> request (1-based) to <paramref name="method"/> <paramref name="path"/> before it
  /// arrives, so it is not in <see cref="Requests"/> until the test completes the returned gate: the page has moved on
  /// to sending it, the server has not seen it yet.
  /// </summary>
  public TaskCompletionSource HoldBeforeArrival(HttpMethod method, string path, int nth)
  {
    var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    _arrivalHolds[(method, path)] = (nth, gate);
    return gate;
  }

  public T? BodyOf<T>(HttpMethod method, string path) =>
    Requests.LastOrDefault(r => r.Method == method && r.PathAndQuery == path).Body is { } body
      ? JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web)
      : default;

  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
  {
    var path = request.RequestUri!.AbsolutePath;
    var sent = _sent[(request.Method, path)] = _sent.GetValueOrDefault((request.Method, path)) + 1;
    if (_arrivalHolds.TryGetValue((request.Method, path), out var hold) && hold.Nth == sent)
      await hold.Gate.Task.WaitAsync(ct);
    var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
    Requests.Add((request.Method, request.RequestUri.PathAndQuery, body));
    SeatTokens.Add((request.Method, request.RequestUri.PathAndQuery,
      request.Headers.TryGetValues(Hoss.Domain.SeatToken.Header, out var tokens) ? tokens.Single() : null));
    Visits.Add(request.Headers.TryGetValues(Hoss.Features.Usage.Visit.Header, out var visits) ? visits.Single() : null);
    Devices.Add((request.Method, request.RequestUri.PathAndQuery,
      request.Headers.TryGetValues(Hoss.Features.Usage.Device.Header, out var devices) ? devices.Single() : null));
    InboxKeys.Add((request.Method, request.RequestUri.PathAndQuery,
      request.Headers.TryGetValues(Hoss.Features.FeedbackInbox.InboxKey.Header, out var keys) ? keys.Single() : null));

    if (_conflicts.TryGetValue((request.Method, path), out var left) && left > 0)
    {
      _conflicts[(request.Method, path)] = left - 1;
      return new HttpResponseMessage(HttpStatusCode.Conflict);
    }

    if (_replies.TryGetValue((request.Method, path), out var reply))
      return reply();

    if (request.Method == HttpMethod.Get && path.StartsWith("/api/games/", StringComparison.Ordinal))
    {
      var game = Game;
      if (_heldReads is not null)
      {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _heldReads.Add(gate);
        await gate.Task.WaitAsync(ct);
      }

      if (game is null)
        return new HttpResponseMessage(HttpStatusCode.NotFound);
      var served = ResultsAsGiven ? game : Served.Results(game);
      // The advice rides only on a read that asks for it (?advice=true), as on the server.
      if (!request.RequestUri.Query.Contains("advice=true", StringComparison.Ordinal))
        served = served with { Advice = null };
      return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(served) };
    }

    return new HttpResponseMessage(HttpStatusCode.NotFound);
  }
}
