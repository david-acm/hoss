using Hoss.Domain;
using Hoss.WebTests.Harness.Chaos;
using Hoss.Features.Bots;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Wolverine.Runtime;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// The chaos host's lifecycle (#90): a graceful restart, a kill and a second instance, all on the collection's one SQL
/// Server container, with the players' circuits carrying on across them through <see cref="ChaosIngress"/>.
/// </summary>
[Trait("Category", "Chaos")]
public class ChaosHostShould(ChaosAppFixture fixture) : ChaosExperiment(fixture)
{
  [Fact]
  public async Task Restart_on_the_same_database_with_the_players_carrying_on()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var before = await LedgerAsync(gameId);
    var old = Host;

    await Fixture.RestartAsync();

    Host.Should().NotBeSameAs(old);
    (await LedgerAsync(gameId)).ToString().Should().Be(before.ToString(), "the new host reads the same stream");
    await bob.ReadyAsync();    // through the ingress, to the new host
    await ann.ReadyAsync();    // Bob hears of this only if his hub reconnected to the new host
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Kill_the_host_mid_hand_and_play_on_against_a_new_one()
  {
    var ann = Player("Ann");
    var gameId = await ann.PlayWithBotsAsync(BotLevel.Easy);
    await SteadyState.SettleAsync(() => ReadServerAsync(gameId), Pushes, [ann]);
    var killed = Host.Services.GetRequiredService<IWolverineRuntime>();

    await Fixture.KillAsync();

    ((WolverineRuntime)killed).StopMode.Should().Be(StopMode.Quick, "the killed node neither drained nor released what it owned");
    await PlayUntilAsync(gameId, ledger => ledger.Count<V1.HandScored>() >= 1, ann);
    await AssertSteadyStateAsync(gameId, [ann]);
  }

  [Fact]
  public async Task Run_a_second_instance_on_the_same_database()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var second = await Fixture.StartSecondInstanceAsync();
    var cid = Player("Cid", server: () => second);   // Cid's circuit and hub are on the second instance

    await cid.OpenAsync(gameId);
    await cid.SitDownAsync(Team.NorthSouth);

    (await ReadAsync(() => second, gameId)).Version.Should().Be((await ReadServerAsync(gameId)).Version, "both instances serve one stream");
    await TrackAsync(() => bob.ReadyAsync());   // committed and pushed by the first instance only
    await cid.RefreshAsync();                    // no backplane: the second instance's hub never hears of it
    await AssertSteadyStateAsync(gameId, [ann, bob, cid]);
    await SteadyState.NoDeadLettersAsync(second);
  }

  [Fact]
  public async Task Make_the_bots_think_on_every_host_until_the_next_reset()
  {
    Fixture.BotsThink(TimeSpan.FromDays(1));
    await Fixture.RestartAsync();

    Delays(Host).Should().Be((TimeSpan.FromDays(1), TimeSpan.FromDays(1), TimeSpan.FromDays(1)), "a host started later thinks as long");
    await Fixture.ResetAsync();
    Delays(Host).Should().Be((TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero), "each experiment starts with bots that move at once");
  }

  private static (TimeSpan MoveMin, TimeSpan MoveMax, TimeSpan Deal) Delays(Alba.IAlbaHost host) =>
    host.Services.GetRequiredService<IOptions<BotSettings>>().Value is var bots ? (bots.MoveDelayMin, bots.MoveDelayMax, bots.DealDelay) : default;
}
