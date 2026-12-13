using Hoss.Domain;
using Hoss.WebTests.Harness.Chaos;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// The harness end to end with no fault injected: real circuits (<see cref="ChaosPlayer"/>) play whole hands against the
/// chaos host through the real hub, and every steady-state check holds. If these fail, the harness (or main) is broken,
/// and no experiment built on it means anything.
/// </summary>
[Trait("Category", "Chaos")]
public class ChaosPlayerShould(ChaosAppFixture fixture) : ChaosExperiment(fixture)
{
  [Fact]
  public async Task Play_a_hand_with_three_bots_to_the_score()
  {
    var ann = Player("Ann");
    var gameId = await ann.PlayWithBotsAsync(BotLevel.Easy);

    await PlayUntilAsync(gameId, ledger => ledger.Count<V1.HandScored>() >= 1, ann);

    ann.PushesReceived.Should().BePositive("the bots' moves reach Ann's page through the real hub");
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Play_a_hand_with_four_people_to_the_score()
  {
    var ann = Player("Ann");
    var bob = Player("Bob");
    var cid = Player("Cid");
    var dee = Player("Dee");
    var gameId = await ann.CreateGameAsync();
    await ann.SitDownAsync(Team.NorthSouth);
    foreach (var (player, team) in new[] { (bob, Team.EastWest), (cid, Team.NorthSouth), (dee, Team.EastWest) })
    {
      await player.OpenAsync(gameId);
      await player.SitDownAsync(team);
    }

    foreach (var player in new[] { ann, bob, cid, dee })
      await player.ReadyAsync();

    await PlayUntilAsync(gameId, ledger => ledger.Count<V1.HandScored>() >= 1, ann, bob, cid, dee);

    new[] { ann, bob, cid, dee }.Should().OnlyContain(p => p.PushesReceived > 0, "every page follows the others' moves through the real hub");
    await AssertSteadyStateAsync(gameId, [ann, bob, cid, dee]);
  }
}
