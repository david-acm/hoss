using Hoss.Features;
using Hoss.Features.GetFeatures;
using Hoss.Features.RateLimits;
using Hoss.Features.Usage;
using Hoss.RateLimits;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.WebTests.RateLimits;

/// <summary>
/// The rate limits on the wire (docs/decisions/0012-rate-limits.md): with the <c>RateLimits</c> flag on, a request past
/// a limit is a 429 ProblemDetails with <c>Retry-After</c>; with it off (the default) it goes through and is logged once.
/// The web pages' own calls (the relay key) skip the per-client limits, but their reads are counted per page (the visit);
/// a client's live connections are held at a limit at once, the web host's own (the game hub's) aside. The test hosts
/// switch the flag off, as staging and dev do; a test here switches it. The numbers themselves are pinned in
/// <c>Hoss.Tests</c>; this opens games, the cheapest limited request.
/// </summary>
public class RateLimitsShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const string Ann = "203.0.113.7";
  private const string Bob = "198.51.100.20";
  private const int PerMinute = 10;
  private const int ReadsPerMinute = 600;
  private static readonly int LiveLimit = RateLimitRules.LiveConnections.Count;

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
  public async Task Answer_429_past_a_clients_reads()
  {
    LimitsOn();
    var gameId = await OpenGames(1, Ann);
    Budget.Take(LimitedAction.Read, Ann);
    for (var i = 1; i < ReadsPerMinute; i++)
      Budget.Take(LimitedAction.Read, Ann);

    await Read(gameId, s => s.WithRequestHeader("X-Forwarded-For", Ann), 429);
    await Read(gameId, s => s.WithRequestHeader("X-Forwarded-For", Bob), 200);
  }

  [Fact]
  public async Task Count_a_web_pages_reads_by_its_visit()
  {
    LimitsOn();
    var gameId = await OpenGames(1, Ann);
    var key = Host.Services.GetRequiredService<RelayKey>();
    var busy = Guid.NewGuid();
    for (var i = 0; i < ReadsPerMinute; i++)
      Budget.Take(LimitedAction.Read, $"visit {busy}");

    await Read(gameId, s => Page(s, key, busy), 429);
    await Read(gameId, s => Page(s, key, Guid.NewGuid()), 200);
  }

  [Fact]
  public async Task Refuse_a_new_live_connection_once_a_client_holds_the_limit()
  {
    LimitsOn();
    Hold(LiveLimit, Ann);

    var result = await Host.Scenario(s =>
    {
      s.Post.Url("/hubs/game/negotiate?negotiateVersion=1");
      s.WithRequestHeader("X-Forwarded-For", Ann);
      s.StatusCodeShouldBe(429);
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(ProblemTitles.TooManyRequests);
    result.Context.Response.Headers.RetryAfter.ToString().Should().Be("60");
  }

  [Fact]
  public async Task Let_the_web_hosts_own_live_connections_through()
  {
    LimitsOn();
    Hold(LiveLimit, Ann);
    var key = Host.Services.GetRequiredService<RelayKey>();

    await Host.Scenario(s =>
    {
      s.Post.Url("/hubs/game/negotiate?negotiateVersion=1");
      s.WithRequestHeader("X-Forwarded-For", Ann);
      s.WithRequestHeader(RelayKey.Header, key.Value);
      s.StatusCodeShouldBeOk();
    });
  }

  [Fact]
  public async Task Let_a_live_connection_through_and_log_it_once_while_limits_are_off()
  {
    Flags(on: false);
    Hold(LiveLimit, Ann);

    for (var i = 0; i < 2; i++)
      await Host.Scenario(s =>
      {
        s.Post.Url("/hubs/game/negotiate?negotiateVersion=1");
        s.WithRequestHeader("X-Forwarded-For", Ann);
        s.StatusCodeShouldBeOk();
      });

    Logs.All.Where(e => e.Category == RateLimiting.Category).Should().ContainSingle().Which.Properties.Should()
      .Contain("Limit", "Live per client at once").And.Contain("Enforced", false);
  }

  [Fact]
  public void Enforce_the_limits_unless_a_host_switches_them_off() =>
    HossFeatures.Defaults[HossFeatures.RateLimits].Should().BeTrue("production enforces them; staging, dev and the tests switch them off");

  private RequestBudget Budget => Host.Services.GetRequiredService<RequestBudget>();

  private void Hold(int count, string client)
  {
    var live = Host.Services.GetRequiredService<LiveConnections>();
    for (var i = 0; i < count; i++)
      live.Open(client);
  }

  private static void Page(Alba.Scenario s, RelayKey key, Guid visit)
  {
    s.WithRequestHeader("X-Forwarded-For", Ann);
    s.WithRequestHeader(RelayKey.Header, key.Value);
    s.WithRequestHeader(Visit.Header, visit.ToString());
  }

  private async Task Read(int gameId, Action<Alba.Scenario> who, int status) =>
    await Host.Scenario(s =>
    {
      s.Get.Url($"/api/games/{gameId}");
      who(s);
      s.StatusCodeShouldBe(status);
    });

  private void LimitsOn() => Flags(on: true);

  private void Flags(bool on)
  {
    var flags = Host.Services.GetRequiredService<FeatureFlags>();
    flags.Set(new Dictionary<string, bool>(flags.All) { [HossFeatures.RateLimits] = on });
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
