using Hoss.RateLimits;

namespace Hoss.Tests.RateLimits;

/// <summary>
/// The counts behind the limits: fixed UTC windows, per client and overall, a refused request using nothing, the first
/// refusal marked for the log, and the web pages' own calls counted overall only.
/// </summary>
public class RequestBudgetShould
{
  private const string Ann = "203.0.113.7";
  private const string Bob = "198.51.100.20";

  private readonly Clock _clock = new(new DateTimeOffset(2026, 12, 17, 20, 15, 0, TimeSpan.Zero));
  private readonly RequestBudget _budget;

  public RequestBudgetShould() => _budget = new RequestBudget(_clock);

  [Fact]
  public void Allow_a_client_its_limit_in_a_window()
  {
    for (var i = 0; i < 10; i++)
      _budget.Take(LimitedAction.OpenGame, Ann).IsAllowed.Should().BeTrue($"game {i + 1} of 10 fits");
  }

  [Fact]
  public void Refuse_the_request_past_the_limit_until_the_window_ends()
  {
    _clock.Now = _clock.Now.AddSeconds(45);
    Take(10, LimitedAction.OpenGame, Ann);

    var verdict = _budget.Take(LimitedAction.OpenGame, Ann);

    verdict.IsAllowed.Should().BeFalse();
    verdict.RefusedBy!.Name.Should().Be("OpenGame per client per minute");
    verdict.RetryAfter.Should().Be(TimeSpan.FromSeconds(15), "the minute started at 20:15:00");
  }

  [Fact]
  public void Allow_the_client_again_in_the_next_window()
  {
    Take(10, LimitedAction.OpenGame, Ann);

    _clock.Now = _clock.Now.AddMinutes(1);

    _budget.Take(LimitedAction.OpenGame, Ann).IsAllowed.Should().BeTrue();
  }

  [Fact]
  public void Count_each_client_on_its_own()
  {
    Take(10, LimitedAction.OpenGame, Ann);

    _budget.Take(LimitedAction.OpenGame, Bob).IsAllowed.Should().BeTrue();
  }

  [Fact]
  public void Count_each_action_on_its_own()
  {
    Take(10, LimitedAction.OpenGame, Ann);

    _budget.Take(LimitedAction.Join, Ann).IsAllowed.Should().BeTrue();
  }

  [Fact]
  public void Hold_a_client_to_its_hourly_limit_across_minutes()
  {
    for (var minute = 0; minute < 6; minute++)
    {
      Take(10, LimitedAction.OpenGame, Ann);
      _clock.Now = _clock.Now.AddMinutes(1);
    }

    _budget.Take(LimitedAction.OpenGame, Ann).RefusedBy!.Name.Should().Be("OpenGame per client per hour");
  }

  [Fact]
  public void Hold_everyone_together_to_the_overall_limit()
  {
    for (var client = 0; client < 40; client++)
      Take(5, LimitedAction.Feedback, $"192.0.2.{client}");

    var verdict = _budget.Take(LimitedAction.Feedback, Bob);

    verdict.RefusedBy!.Name.Should().Be("Feedback overall per day");
    verdict.RetryAfter.Should().Be(TimeSpan.FromHours(3.75), "the day ends at midnight UTC");
  }

  [Fact]
  public void Leave_opening_games_by_everyone_together_to_the_table_limits()
  {
    for (var client = 0; client < 100; client++)
      Take(10, LimitedAction.OpenGame, $"client-{client}");

    for (var i = 0; i < 1000; i++)
      _budget.Take(LimitedAction.OpenGame, client: null).IsAllowed.Should().BeTrue($"page call {i + 1} has no overall cap");
  }

  [Fact]
  public void Use_nothing_for_a_refused_request()
  {
    Take(10, LimitedAction.OpenGame, Ann);
    for (var i = 0; i < 50; i++)
      _budget.Take(LimitedAction.OpenGame, Ann);

    _clock.Now = _clock.Now.AddMinutes(1);

    for (var i = 0; i < 10; i++)
      _budget.Take(LimitedAction.OpenGame, Ann).IsAllowed.Should().BeTrue("the 50 refused games took nothing from the hour");
  }

  [Fact]
  public void Mark_only_the_first_refusal_in_a_window()
  {
    Take(10, LimitedAction.OpenGame, Ann);

    var verdicts = Enumerable.Range(0, 3).Select(_ => _budget.Take(LimitedAction.OpenGame, Ann)).ToList();

    verdicts.Select(v => v.FirstRefusal).Should().Equal(true, false, false);
  }

  [Fact]
  public void Mark_the_first_refusal_again_in_the_next_window()
  {
    Take(10, LimitedAction.OpenGame, Ann);
    _budget.Take(LimitedAction.OpenGame, Ann);
    _clock.Now = _clock.Now.AddMinutes(1);
    Take(10, LimitedAction.OpenGame, Ann);

    _budget.Take(LimitedAction.OpenGame, Ann).FirstRefusal.Should().BeTrue();
  }

  [Fact]
  public void Let_the_web_pages_own_calls_past_the_per_client_limits()
  {
    for (var i = 0; i < 60; i++)
      _budget.Take(LimitedAction.OpenGame, client: null).IsAllowed.Should().BeTrue($"page call {i + 1} is not one client's");
  }

  [Fact]
  public void Count_the_web_pages_own_calls_in_the_overall_limit()
  {
    for (var i = 0; i < 200; i++)
      _budget.Take(LimitedAction.Feedback, client: null);

    _budget.Take(LimitedAction.Feedback, Ann).RefusedBy!.Name.Should().Be("Feedback overall per day");
  }

  [Fact]
  public void Hold_a_client_to_six_hundred_reads_a_minute()
  {
    Take(600, LimitedAction.Read, Ann);

    _budget.Take(LimitedAction.Read, Ann).RefusedBy!.Name.Should().Be("Read per client per minute");
  }

  [Fact]
  public void Forget_every_count_when_cleared()
  {
    Take(10, LimitedAction.OpenGame, Ann);

    _budget.Clear();

    _budget.Take(LimitedAction.OpenGame, Ann).IsAllowed.Should().BeTrue();
  }

  [Fact]
  public void Count_a_new_client_overall_only_once_it_holds_the_most_clients()
  {
    for (var client = 0; client < RequestBudget.MaxClients; client++)
      _budget.Take(LimitedAction.Join, $"client-{client}");

    for (var i = 0; i < 31; i++)
      _budget.Take(LimitedAction.Join, Ann).IsAllowed.Should().BeTrue("a client past the cap is not counted on its own");
  }

  [Fact]
  public void Drop_old_windows_to_make_room_for_new_clients()
  {
    for (var client = 0; client < RequestBudget.MaxClients; client++)
      _budget.Take(LimitedAction.Join, $"client-{client}");
    _clock.Now = _clock.Now.AddMinutes(1);

    Take(30, LimitedAction.Join, Ann);

    _budget.Take(LimitedAction.Join, Ann).IsAllowed.Should().BeFalse("last minute's clients no longer take up room");
  }

  private void Take(int count, LimitedAction action, string client)
  {
    for (var i = 0; i < count; i++)
      _budget.Take(action, client).IsAllowed.Should().BeTrue($"request {i + 1} of {count} fits");
  }

  private sealed class Clock(DateTimeOffset now) : TimeProvider
  {
    public DateTimeOffset Now { get; set; } = now;

    public override DateTimeOffset GetUtcNow() => Now;
  }
}
