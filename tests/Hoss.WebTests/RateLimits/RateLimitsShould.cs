using Hoss.Features;
using Hoss.Features.GetFeatures;
using Hoss.Features.RateLimits;
using Hoss.RateLimits;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.WebTests.RateLimits;

/// <summary>
/// The rate limits on the wire (docs/decisions/0011-rate-limits.md): with the <c>RateLimits</c> flag on, a request past
/// a limit is a 429 ProblemDetails with <c>Retry-After</c>; with it off (the default) it goes through and is logged once.
/// The web pages' own calls (the relay key) skip the per-client limits. The numbers themselves are pinned in
/// <c>Hoss.Tests</c>; this opens games, the cheapest limited request.
/// </summary>
public class RateLimitsShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const string Ann = "203.0.113.7";
  private const string Bob = "198.51.100.20";
  private const int PerMinute = 10;

  [Fact]
  public async Task Answer_429_with_retry_after_past_a_clients_limit_once_limits_are_on()
  {
    LimitsOn();
    await OpenGames(PerMinute, Ann);

    var result = await Host.Scenario(s =>
    {
      s.Post.Url("/api/games");
      s.WithRequestHeader("X-Forwarded-For", Ann);
      s.StatusCodeShouldBe(429);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(ProblemTitles.TooManyRequests);
    result.Context.Response.Headers.RetryAfter.ToString().Should().Be("60", "the fake clock stands on the minute");
  }

  [Fact]
  public async Task Keep_counting_each_client_on_its_own()
  {
    LimitsOn();
    await OpenGames(PerMinute, Ann);

    await OpenGames(1, Bob);
  }

  [Fact]
  public async Task Let_the_request_through_and_log_it_once_while_limits_are_off()
  {
    await OpenGames(PerMinute + 3, Ann);

    var lines = Logs.All.Where(e => e.Category == RateLimiting.Category).ToList();
    lines.Should().ContainSingle("only the first refusal in a window is logged").Which.Properties.Should()
      .Contain("Limit", "OpenGame per client per minute").And.Contain("Enforced", false);
  }

  [Fact]
  public async Task Never_log_the_clients_address()
  {
    await OpenGames(PerMinute + 1, Ann);

    Logs.All.Where(e => e.Category == RateLimiting.Category).Should().ContainSingle()
      .Which.Properties.Values.Select(v => v?.ToString()).Should().NotContain(v => v != null && v.Contains(Ann));
  }

  [Fact]
  public async Task Let_the_web_pages_own_calls_past_a_clients_limit()
  {
    LimitsOn();
    var key = Host.Services.GetRequiredService<RelayKey>();

    for (var i = 0; i < PerMinute + 1; i++)
      await TrackScenarioAsync(s =>
      {
        s.Post.Url("/api/games");
        s.WithRequestHeader("X-Forwarded-For", Ann);
        s.WithRequestHeader(RelayKey.Header, key.Value);
        s.StatusCodeShouldBeOk();
      });
  }

  [Fact]
  public async Task Count_a_call_with_the_wrong_relay_key_as_the_clients_own()
  {
    LimitsOn();
    await OpenGames(PerMinute, Ann);

    await Host.Scenario(s =>
    {
      s.Post.Url("/api/games");
      s.WithRequestHeader("X-Forwarded-For", Ann);
      s.WithRequestHeader(RelayKey.Header, "a-guess");
      s.StatusCodeShouldBe(429);
    });
  }

  [Fact]
  public async Task Leave_reads_alone()
  {
    LimitsOn();
    var gameId = await OpenGames(PerMinute, Ann);

    await Host.Scenario(s =>
    {
      s.Get.Url($"/api/games/{gameId}");
      s.WithRequestHeader("X-Forwarded-For", Ann);
      s.StatusCodeShouldBeOk();
    });
  }

  private void LimitsOn()
  {
    var flags = Host.Services.GetRequiredService<FeatureFlags>();
    flags.Set(new Dictionary<string, bool>(flags.All) { [HossFeatures.RateLimits] = true });
  }

  /// <summary>Opens <paramref name="count"/> games as <paramref name="client"/>, each answered 200; returns the last one's code.</summary>
  private async Task<int> OpenGames(int count, string client)
  {
    var gameId = 0;
    for (var i = 0; i < count; i++)
    {
      // Tracked, so the GameChanged each one cascades can't land in a later test's tracked session.
      var (result, _) = await TrackScenarioAsync(s =>
      {
        s.Post.Url("/api/games");
        s.WithRequestHeader("X-Forwarded-For", client);
        s.StatusCodeShouldBeOk();
      });
      gameId = (await result.ReadAsJsonAsync<Hoss.Features.CreateGame.CreateGameResponse>())!.GameId;
    }

    return gameId;
  }
}
