using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Hoss.Domain;
using Microsoft.AspNetCore.Http;

namespace Hoss.WebTests.Harness;

/// <summary>
/// The seat tokens the arrange helpers were handed (<see cref="Api.JoinAsync"/>), like the browsers that took the
/// seats: every request to a seat's route (<c>/players/{playerId}/...</c>, or <c>GET ?playerId=</c>) that sends no
/// <see cref="SeatToken.Header"/> of its own goes out with that seat's token (docs/decisions/0005-seat-tokens.md).
/// A seat joined any other way is unknown here, which is how a test calls without the token. Cleared per test.
/// </summary>
public sealed partial class SeatKeys
{
  private readonly ConcurrentDictionary<(int GameId, int PlayerId), string> _tokens = new();

  public void Remember(int gameId, int playerId, string token) => _tokens[(gameId, playerId)] = token;

  public string? For(int gameId, int playerId) => _tokens.GetValueOrDefault((gameId, playerId));

  public void Clear() => _tokens.Clear();

  /// <summary>Sends the known token with a request to a seat that names none.</summary>
  public void Attach(HttpContext context)
  {
    var request = context.Request;
    if (request.Headers.ContainsKey(SeatToken.Header) || SeatRoute().Match(request.Path.Value ?? "") is not { Success: true } route)
      return;

    var player = route.Groups["player"].Success ? route.Groups["player"].Value : request.Query["playerId"].ToString();
    if (int.TryParse(route.Groups["game"].Value, out var gameId) && int.TryParse(player, out var playerId) && For(gameId, playerId) is { } token)
      request.Headers[SeatToken.Header] = token;
  }

  /// <summary>The test host's first middleware (Alba's BeforeEach runs before the scenario sets the URL).</summary>
  public IStartupFilter Middleware() => new AttachFilter(this);

  private sealed class AttachFilter(SeatKeys keys) : IStartupFilter
  {
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
      app.Use((context, call) =>
      {
        keys.Attach(context);
        return call(context);
      });
      next(app);
    };
  }

  [GeneratedRegex(@"^/api/games/(?<game>\d+)(/players/(?<player>\d+)(/.*)?)?$")]
  private static partial Regex SeatRoute();
}
