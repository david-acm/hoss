using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.Rematch;
using Hoss.Realtime;
using Hoss.WebTests.Harness;
using static Hoss.Domain.HossEvents;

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

  // #405: a page may show the push's view in place of its own read, so the push carries every public field the read
  // (GET /api/games/{id}, no viewer) has, the ones GetGame adds beside the stored game included.
  [Fact]
  public async Task Push_the_same_public_view_a_read_shows_while_a_hand_is_played()
  {
    var gameId = await Host.SeedGameAsync(424351, Seeded.Dealt);
    Hub.Clear();

    await Host.InvokeMessageAndWaitAsync(new GameChanged(gameId));

    PushedView().Should().BeEquivalentTo((await Host.GetAsJson<GameResponse>($"/api/games/{gameId}"))!,
      o => o.ComparingRecordsByMembers().Excluding(v => v.TraceParent));
  }

  [Fact]
  public async Task Push_the_series_a_read_shows_once_a_rematch_is_won()
  {
    await Host.SeedGameAsync(424352, [.. Seeded.Won, new V1.RematchStarted(new GameId(424353))]);
    await Host.SeedGameAsync(424353, [.. Seeded.Dealt, new V1.GameWon(Team.EastWest)]);
    Hub.Clear();

    await Host.InvokeMessageAndWaitAsync(new GameChanged(424353));

    var pushed = PushedView();
    pushed.Series.Should().Be(new SeriesView(2, NorthSouth: 1, EastWest: 1), "the game-won screen may show the pushed view");
    pushed.Should().BeEquivalentTo((await Host.GetAsJson<GameResponse>("/api/games/424353"))!,
      o => o.ComparingRecordsByMembers().Excluding(v => v.TraceParent));
  }

  [Fact]
  public async Task Leave_the_series_out_of_a_lobby_push_which_the_lobby_reads_itself()
  {
    var first = await Host.SeedGameAsync(424354, Seeded.Won);
    // Tracked, so the pushes the rematch cascades land before the clear, not in the push under test.
    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Url($"/api/games/{first}/players/{Seeded.Bob.Value}/rematch");
      s.StatusCodeShouldBeOk();
    });
    var rematch = (await result.ReadAsJsonAsync<RematchResponse>())!.RematchGameId;
    Hub.Clear();

    await Host.InvokeMessageAndWaitAsync(new GameChanged(rematch));

    PushedView().Series.Should().BeNull("the rematch chain's query has no index, and a lobby push is never applied (#405)");
    (await Host.GetAsJson<GameResponse>($"/api/games/{rematch}"))!.Series.Should().Be(new SeriesView(2, NorthSouth: 1, EastWest: 0));
  }

  private GameResponse PushedView() => (GameResponse)Hub.Pushes.Should().ContainSingle().Subject.Args.Single()!;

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
