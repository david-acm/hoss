using Hoss.Load;

namespace Hoss.Tests.Load;

public class LoadPlanShould
{
  private static LoadOptions Options(LoadScenario scenario, int tables, TimeSpan duration, int ramp) =>
    new(new Uri("http://localhost:5080"), scenario, "r", tables, duration, ramp, 0.5, 1, "out");

  [Fact]
  public void Hold_the_tables_for_the_whole_steady_run() =>
    LoadPlan.For(Options(LoadScenario.S1, 5, TimeSpan.FromMinutes(5), ramp: 10))
      .Should().Equal(new LoadStage(5, TimeSpan.FromMinutes(5)));

  [Fact]
  public void Add_the_ramp_at_the_start_of_each_minute() =>
    LoadPlan.For(Options(LoadScenario.S2, 2, TimeSpan.FromSeconds(150), ramp: 5)).Should().Equal(
      new LoadStage(2, TimeSpan.FromMinutes(1)),
      new LoadStage(7, TimeSpan.FromMinutes(1)),
      new LoadStage(12, TimeSpan.FromSeconds(30)));

  [Fact]
  public void Hold_steady_when_a_ramp_adds_nothing() =>
    LoadPlan.For(Options(LoadScenario.S6, 3, TimeSpan.FromMinutes(4), ramp: 0))
      .Should().Equal(new LoadStage(3, TimeSpan.FromMinutes(4)));

  [Theory]
  [InlineData(LoadScenario.S1, false)]
  [InlineData(LoadScenario.S2, true)]
  [InlineData(LoadScenario.S6, true)]
  public void Stop_only_a_ramp_when_it_breaks(LoadScenario scenario, bool stops) =>
    LoadPlan.StopsOnBreak(scenario).Should().Be(stops);

  [Theory]
  [InlineData(0.0, 0)]
  [InlineData(1.0, 12)]
  [InlineData(0.5, 6)]
  [InlineData(0.25, 3)]
  public void Spread_the_bot_tables_evenly(double share, int botTables)
  {
    var mix = Enumerable.Range(0, 12).Select(i => TableMix.IsBotTable(i, share)).ToList();

    mix.Count(b => b).Should().Be(botTables);
  }

  [Fact]
  public void Alternate_the_table_kinds_at_half_bots() =>
    Enumerable.Range(0, 12).Select(i => TableMix.IsBotTable(i, 0.5))
      .Should().Equal(false, true, false, true, false, true, false, true, false, true, false, true);
}
