using Hoss.RateLimits;

namespace Hoss.Tests.RateLimits;

/// <summary>Which requests are limited, and the owner's numbers for each (docs/decisions/0012-rate-limits.md).</summary>
public class RateLimitRulesShould
{
  [Theory]
  [InlineData("POST", "/api/games", LimitedAction.OpenGame)]
  [InlineData("POST", "/api/games/with-bots", LimitedAction.OpenGame)]
  [InlineData("POST", "/api/games/123456/players/2/rematch", LimitedAction.OpenGame)]
  [InlineData("POST", "/api/games/123456/players", LimitedAction.Join)]
  [InlineData("POST", "/api/feedback", LimitedAction.Feedback)]
  [InlineData("POST", "/_blazor/negotiate", LimitedAction.Connect)]
  [InlineData("post", "/API/Games/", LimitedAction.OpenGame)]
  [InlineData("GET", "/api/games/123456", LimitedAction.Read)]
  public void Name_the_action_of_a_limited_request(string method, string path, LimitedAction action) =>
    RateLimitRules.ActionFor(method, path).Should().Be(action);

  [Theory]
  [InlineData("GET", "/api/games/abc")]
  [InlineData("GET", "/api/games")]
  [InlineData("GET", "/api/feedback")]
  [InlineData("POST", "/api/games/123456/players/2/cards")]
  [InlineData("POST", "/api/games/123456/players/2/bots")]
  [InlineData("POST", "/api/games/abc/players")]
  [InlineData("POST", "/api/usage")]
  [InlineData("POST", "/_blazor/disconnect")]
  [InlineData("GET", "/")]
  [InlineData("POST", null)]
  public void Leave_every_other_request_alone(string method, string? path) =>
    RateLimitRules.ActionFor(method, path).Should().BeNull();

  [Fact]
  public void Let_a_client_open_ten_games_a_minute_and_sixty_an_hour_and_leave_everyone_together_to_the_table_limits() =>
    RateLimitRules.LimitsFor(LimitedAction.OpenGame).Should().Equal(
      new Limit("OpenGame per client per minute", 10, TimeSpan.FromMinutes(1), PerClient: true),
      new Limit("OpenGame per client per hour", 60, TimeSpan.FromHours(1), PerClient: true));

  [Fact]
  public void Let_a_client_take_thirty_seats_a_minute() =>
    RateLimitRules.LimitsFor(LimitedAction.Join).Should().Equal(
      new Limit("Join per client per minute", 30, TimeSpan.FromMinutes(1), PerClient: true));

  [Fact]
  public void Let_a_client_send_five_feedbacks_in_ten_minutes_and_twenty_a_day_and_everyone_two_hundred_a_day() =>
    RateLimitRules.LimitsFor(LimitedAction.Feedback).Should().Equal(
      new Limit("Feedback per client per 10 minutes", 5, TimeSpan.FromMinutes(10), PerClient: true),
      new Limit("Feedback per client per day", 20, TimeSpan.FromDays(1), PerClient: true),
      new Limit("Feedback overall per day", 200, TimeSpan.FromDays(1), PerClient: false));

  [Fact]
  public void Let_a_client_open_sixty_live_connections_a_minute() =>
    RateLimitRules.LimitsFor(LimitedAction.Connect).Should().Equal(
      new Limit("Connect per client per minute", 60, TimeSpan.FromMinutes(1), PerClient: true));

  [Fact]
  public void Let_a_client_read_a_game_six_hundred_times_a_minute() =>
    RateLimitRules.LimitsFor(LimitedAction.Read).Should().Equal(
      new Limit("Read per client per minute", 600, TimeSpan.FromMinutes(1), PerClient: true));

  [Fact]
  public void Let_a_client_hold_thirty_live_connections_at_once() =>
    RateLimitRules.LiveConnections.Should().Be(
      new Limit("Live per client at once", 30, TimeSpan.FromMinutes(1), PerClient: true));

  [Theory]
  [InlineData("POST", "/_blazor/negotiate", false, LiveRequest.Negotiate)]
  [InlineData("POST", "/hubs/game/negotiate", false, LiveRequest.Negotiate)]
  [InlineData("GET", "/_blazor", true, LiveRequest.Transport)]
  [InlineData("GET", "/hubs/game", true, LiveRequest.Transport)]
  [InlineData("POST", "/hubs/game", true, LiveRequest.Transport)]
  public void Name_a_live_connections_requests(string method, string path, bool hasId, LiveRequest request) =>
    RateLimitRules.LiveRequestFor(method, path, hasId).Should().Be(request);

  [Theory]
  [InlineData("GET", "/_blazor", false)]
  [InlineData("GET", "/hubs/game/negotiate", false)]
  [InlineData("POST", "/_blazor/disconnect", false)]
  [InlineData("GET", "/api/games/1", true)]
  [InlineData("GET", null, true)]
  public void Leave_every_other_request_out_of_live_connections(string method, string? path, bool hasId) =>
    RateLimitRules.LiveRequestFor(method, path, hasId).Should().BeNull();

  [Fact]
  public void Count_a_clients_reads_by_its_address() =>
    RateLimitRules.ClientOf(LimitedAction.Read, relayed: false, visit: null, address: "203.0.113.7").Should().Be("203.0.113.7");

  [Fact]
  public void Count_a_web_pages_reads_by_its_visit()
  {
    var visit = Guid.NewGuid();

    RateLimitRules.ClientOf(LimitedAction.Read, relayed: true, visit: visit.ToString(), address: "198.51.100.1")
      .Should().Be($"visit {visit}");
  }

  [Theory]
  [InlineData(null)]
  [InlineData("not-a-visit")]
  public void Count_a_web_pages_reads_without_a_visit_overall_only(string? visit) =>
    RateLimitRules.ClientOf(LimitedAction.Read, relayed: true, visit, address: "198.51.100.1").Should().BeNull();

  [Fact]
  public void Count_a_web_pages_other_calls_overall_only() =>
    RateLimitRules.ClientOf(LimitedAction.OpenGame, relayed: true, Guid.NewGuid().ToString(), "198.51.100.1").Should().BeNull();
}
