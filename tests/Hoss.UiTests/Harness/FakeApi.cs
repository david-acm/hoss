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

  /// <summary>The game every <c>GET /api/games/{id}</c> returns; tests change it between calls.</summary>
  public GameResponse? Game { get; set; }

  public List<(HttpMethod Method, string PathAndQuery, string? Body)> Requests { get; } = [];

  /// <summary>The seat token (<c>X-Hoss-Seat</c>) each request carried, in request order; null when it sent none.</summary>
  public List<(HttpMethod Method, string PathAndQuery, string? Token)> SeatTokens { get; } = [];

  public void Reply(HttpMethod method, string path, object body) =>
    _replies[(method, path)] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) };

  public void Reject(HttpMethod method, string path, string title) =>
    _replies[(method, path)] = () => new HttpResponseMessage(HttpStatusCode.BadRequest)
    {
      Content = JsonContent.Create(new { status = 400, title },
        mediaType: new System.Net.Http.Headers.MediaTypeHeaderValue("application/problem+json")),
    };

  public void Reply(HttpMethod method, string path, HttpStatusCode status) =>
    _replies[(method, path)] = () => new HttpResponseMessage(status);

  public T? BodyOf<T>(HttpMethod method, string path) =>
    Requests.LastOrDefault(r => r.Method == method && r.PathAndQuery == path).Body is { } body
      ? JsonSerializer.Deserialize<T>(body, JsonSerializerOptions.Web)
      : default;

  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
  {
    var path = request.RequestUri!.AbsolutePath;
    var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
    Requests.Add((request.Method, request.RequestUri.PathAndQuery, body));
    SeatTokens.Add((request.Method, request.RequestUri.PathAndQuery,
      request.Headers.TryGetValues(Hoss.Domain.SeatToken.Header, out var tokens) ? tokens.Single() : null));

    if (_replies.TryGetValue((request.Method, path), out var reply))
      return reply();

    if (request.Method == HttpMethod.Get && path.StartsWith("/api/games/", StringComparison.Ordinal))
      return Game is null
        ? new HttpResponseMessage(HttpStatusCode.NotFound)
        : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(Game) };

    return new HttpResponseMessage(HttpStatusCode.NotFound);
  }
}
