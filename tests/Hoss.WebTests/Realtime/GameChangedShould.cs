using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Realtime;
using Hoss.WebTests.Harness;

namespace Hoss.WebTests.Realtime;

/// <summary>
/// The push side of a cascaded <see cref="GameChanged"/>. The hub context is a recording fake (see
/// <see cref="RecordingHubContext"/>); the hub's own wiring is covered by the negotiate test below.
/// </summary>
public class GameChangedShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Push_the_committed_public_view_to_the_game_group()
  {
    var gameId = await Host.CreateGameAsync();
    Hub.Clear();

    await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var push = Hub.Pushes.Should().ContainSingle().Subject;
    push.Group.Should().Be($"game-{gameId}");
    push.Method.Should().Be(GameChangedHandler.Method);
    push.Args.Should().ContainSingle().Which.Should().BeEquivalentTo(new GameResponse(
      gameId,
      [new PlayerView(1, "Ann", Team.NorthSouth, 0, Ready: false, Cards: 0)],
      EveryoneReady: false,
      Hand: []) { Version = 2 }, "the push carries the stream version, as every view does");
  }

  [Fact]
  public async Task Carry_the_moves_traceparent_so_each_screens_re_read_joins_its_trace()
  {
    var gameId = await Host.CreateGameAsync();
    Hub.Clear();
    using var spans = new Telemetry.TracingShould.Spans("Microsoft.AspNetCore", "Wolverine");

    await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);

    var pushed = (GameResponse)Hub.Pushes.Should().ContainSingle().Subject.Args.Single()!;
    System.Diagnostics.ActivityContext.TryParse(pushed.TraceParent, null, out var move).Should().BeTrue(pushed.TraceParent);
    spans.Stopped.Should().Contain(a => a.Source.Name == "Microsoft.AspNetCore" && a.TraceId == move.TraceId,
      "the push belongs to the trace of the join that caused it");
  }

  [Fact]
  public async Task Push_nothing_for_a_game_that_does_not_exist()
  {
    await Host.InvokeMessageAndWaitAsync(new GameChanged(1));

    Hub.Pushes.Should().BeEmpty();
  }

  [Fact]
  public async Task Map_the_hub_at_hubs_game() =>
    await Host.Scenario(s =>
    {
      s.Post.Url("/hubs/game/negotiate?negotiateVersion=1");
      s.StatusCodeShouldBeOk();
    });
}
