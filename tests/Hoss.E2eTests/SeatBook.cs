using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Ui;

namespace Hoss.E2eTests;

/// <summary>
/// The seat tokens of the players these tests seat (docs/decisions/0005-seat-tokens.md), like the browsers that
/// took the seats: learnt from the API's join responses (<see cref="Client"/>) or from a browser that joined
/// (<see cref="LearnAsync"/>), then sent with that seat's API calls and stored in a fresh browser before it opens
/// the seat's page (<see cref="RememberIn(IBrowserContext, string)"/>; <see cref="Screens"/> does this itself).
/// Keyed by game code, which is unique per game, so tests never see each other's seats.
/// </summary>
public static partial class SeatBook
{
  private static readonly ConcurrentDictionary<(int GameId, int PlayerId), RememberedSeat> Seats = new();

  /// <summary>An API client that remembers each seat it joins and sends its token with that seat's calls.</summary>
  public static HttpClient Client(string baseUrl) => new(new Handler { InnerHandler = new HttpClientHandler() }) { BaseAddress = new Uri(baseUrl) };

  /// <summary>Learns the seat a browser page took, from what the app remembered in its localStorage.</summary>
  public static async Task LearnAsync(IPage page)
  {
    var stored = await page.EvaluateAsync<string?>("localStorage.getItem('hoss-seat')");
    if (stored is not null && JsonSerializer.Deserialize<RememberedSeat>(stored, JsonSerializerOptions.Web) is { } seat)
      Seats[(seat.GameId, seat.PlayerId)] = seat;
  }

  /// <summary>Stores the seat a page at <paramref name="path"/> (<c>/games/{id}...?playerId=N</c>) plays, before it opens.</summary>
  public static Task RememberIn(IBrowserContext context, string path) =>
    ScriptFor(path) is { } script ? context.AddInitScriptAsync(script) : Task.CompletedTask;

  /// <inheritdoc cref="RememberIn(IBrowserContext, string)"/>
  public static Task RememberIn(IPage page, string path) =>
    ScriptFor(path) is { } script ? page.AddInitScriptAsync(script) : Task.CompletedTask;

  /// <summary>The <c>hoss-seat</c> localStorage value of a seat this book knows, as the browser that took the seat holds it.</summary>
  public static string Stored(int gameId, int playerId) => JsonSerializer.Serialize(Seats[(gameId, playerId)], JsonSerializerOptions.Web);

  private static string? ScriptFor(string path) =>
    SeatPage().Match(path) is { Success: true } match
    && Seats.TryGetValue((int.Parse(match.Groups["game"].Value), int.Parse(match.Groups["player"].Value)), out var seat)
      ? $"localStorage.setItem('hoss-seat', {JsonSerializer.Serialize(JsonSerializer.Serialize(seat, JsonSerializerOptions.Web))});"
      : null;

  private static string? TokenFor(int gameId, int playerId) => Seats.TryGetValue((gameId, playerId), out var seat) ? seat.Token : null;

  [GeneratedRegex(@"/games/(?<game>\d+)(/play)?\?playerId=(?<player>\d+)")]
  private static partial Regex SeatPage();

  [GeneratedRegex(@"^/api/games/(?<game>\d+)(/players/(?<player>\d+)/.*|/players|/hands)?$")]
  private static partial Regex ApiRoute();

  private sealed class Handler : DelegatingHandler
  {
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
      var route = ApiRoute().Match(request.RequestUri!.AbsolutePath);
      var gameId = route.Success ? int.Parse(route.Groups["game"].Value) : 0;
      JsonElement? body = null;
      if (request.Content is { } content)
      {
        var text = await content.ReadAsStringAsync(ct);   // read once, then send a copy: the original is spent
        request.Content = new StringContent(text, System.Text.Encoding.UTF8, content.Headers.ContentType?.MediaType ?? "application/json");
        body = text.Length == 0 ? null : JsonSerializer.Deserialize<JsonElement>(text);
      }
      var seat = route.Groups["player"].Success ? route.Groups["player"].Value
        : request.Method == HttpMethod.Get ? System.Web.HttpUtility.ParseQueryString(request.RequestUri.Query)["playerId"]
        : body is { ValueKind: JsonValueKind.Object } json && json.TryGetProperty("playerId", out var dealer) ? dealer.ToString()
        : null;
      if (int.TryParse(seat, out var playerId) && TokenFor(gameId, playerId) is { } token)
        request.Headers.Add(SeatToken.Header, token);

      var response = await base.SendAsync(request, ct);
      if (route.Success && request.Method == HttpMethod.Post && request.RequestUri.AbsolutePath.EndsWith("/players", StringComparison.Ordinal)
          && response.IsSuccessStatusCode)
      {
        var text = await response.Content.ReadAsStringAsync(ct);
        response.Content = new StringContent(text, System.Text.Encoding.UTF8, "application/json");
        var joined = JsonSerializer.Deserialize<JsonElement>(text);
        var id = joined.GetProperty("playerId").GetInt32();
        Seats[(gameId, id)] = new RememberedSeat(gameId, id, body!.Value.GetProperty("name").GetString()!, joined.GetProperty("seatToken").GetString());
      }

      // A rematch keeps every person's seat token (ADR 0005): the new game's seats are the same ones.
      if (route.Success && request.Method == HttpMethod.Post && request.RequestUri.AbsolutePath.EndsWith("/rematch", StringComparison.Ordinal)
          && response.IsSuccessStatusCode)
      {
        var text = await response.Content.ReadAsStringAsync(ct);
        response.Content = new StringContent(text, System.Text.Encoding.UTF8, "application/json");
        var next = JsonSerializer.Deserialize<JsonElement>(text).GetProperty("rematchGameId").GetInt32();
        foreach (var kept in Seats.Values.Where(s => s.GameId == gameId).ToList())
          Seats.TryAdd((next, kept.PlayerId), kept with { GameId = next });
      }

      return response;
    }
  }
}
