using Alba;
using Hoss.Domain;
using Hoss.Features.AddBot;
using Hoss.Features.CreateGame;
using Hoss.Features.JoinGame;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.WebTests.Harness;

/// <summary>Arrange helpers that drive the real endpoints (tracked, so nothing leaks into the next session).</summary>
public static class Api
{
  public static async Task<int> CreateGameAsync(this IAlbaHost host)
  {
    IScenarioResult? result = null;
    await host.ExecuteAndWaitAsync(async () => result = await host.Scenario(s =>
    {
      s.Post.Url("/api/games");
      s.StatusCodeShouldBeOk();
    }));
    return (await result!.ReadAsJsonAsync<CreateGameResponse>())!.GameId;
  }

  public static async Task<JoinGameResponse> JoinAsync(this IAlbaHost host, int gameId, string name, Team team)
  {
    IScenarioResult? result = null;
    await host.ExecuteAndWaitAsync(async () => result = await host.Scenario(s =>
    {
      s.Post.Json(new JoinGame(name, team)).ToUrl($"/api/games/{gameId}/players");
      s.StatusCodeShouldBeOk();
    }));
    var joined = (await result!.ReadAsJsonAsync<JoinGameResponse>())!;
    host.Seats().Remember(gameId, joined.PlayerId, joined.SeatToken);
    return joined;
  }

  /// <summary>The seat tokens this host's helpers hold (<see cref="SeatKeys"/>).</summary>
  public static SeatKeys Seats(this IAlbaHost host) => host.Services.GetRequiredService<SeatKeys>();

  /// <summary>
  /// <paramref name="by"/>, a person seated at the table, seats a bot. The harness sends the seat's token when it knows
  /// it (<see cref="SeatKeys"/>); pass <paramref name="token"/> for a seat taken some other way (a page's own join).
  /// </summary>
  public static async Task<AddBotResponse> AddBotAsync(this IAlbaHost host, int gameId, int by, Team team, BotLevel level, string? token = null)
  {
    IScenarioResult? result = null;
    await host.ExecuteAndWaitAsync(async () => result = await host.Scenario(s =>
    {
      s.Post.Json(new AddBotRequest(team, level)).ToUrl($"/api/games/{gameId}/players/{by}/bots");
      if (token is not null)
        s.WithRequestHeader(SeatToken.Header, token);
      s.StatusCodeShouldBeOk();
    }));
    return (await result!.ReadAsJsonAsync<AddBotResponse>())!;
  }
}
