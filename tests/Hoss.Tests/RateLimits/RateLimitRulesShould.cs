using Hoss.RateLimits;

namespace Hoss.Tests.RateLimits;

/// <summary>Which requests are limited, and the owner's numbers for each (docs/decisions/0011-rate-limits.md).</summary>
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
  public void Name_the_action_of_a_limited_request(string method, string path, LimitedAction action) =>
    RateLimitRules.ActionFor(method, path).Should().Be(action);

  [Theory]
  [InlineData("GET", "/api/games/123456")]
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
  public void Let_a_client_open_ten_games_a_minute_and_sixty_an_hour_and_everyone_three_hundred_an_hour() =>
    RateLimitRules.LimitsFor(LimitedAction.OpenGame).Should().Equal(
      new Limit("OpenGame per client per minute", 10, TimeSpan.FromMinutes(1), PerClient: true),
      new Limit("OpenGame per client per hour", 60, TimeSpan.FromHours(1), PerClient: true),
      new Limit("OpenGame overall per hour", 300, TimeSpan.FromHours(1), PerClient: false));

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
}
