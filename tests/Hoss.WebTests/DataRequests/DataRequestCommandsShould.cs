using Alba;
using Hoss.Domain;
using Hoss.Features.SubmitFeedback;
using Hoss.Web.DataRequests;
using Hoss.WebTests.Harness;

namespace Hoss.WebTests.DataRequests;

/// <summary>
/// The two JasperFx commands on the test host's services (<c>RunAsync</c>; <c>Execute</c> only builds the app's host
/// first): their flags reach the removal, a missing flag changes nothing, and the exit code says whether it was done.
/// </summary>
public class DataRequestCommandsShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const int Game = 620_001;

  private Task SeedFinishedGameAsync() => Host.SeedGameAsync(Game, Seeded.Won);

  [Fact]
  public async Task Remove_the_name_given_by_the_flags()
  {
    await SeedFinishedGameAsync();
    using var output = new StringWriter();

    var done = await RedactPlayerCommand.RunAsync(Host.Services, new RedactPlayerInput { GameFlag = Game, NameFlag = "Cid" }, output);

    done.Should().BeTrue();
    (await SnapshotOf(Game))!.Player(Seeded.Cid)!.Name.Should().Be("Player 3");
    output.ToString().Should().NotContain("Cid");
  }

  [Fact]
  public async Task Count_a_dry_run_as_done_and_change_nothing()
  {
    await SeedFinishedGameAsync();

    var done = await RedactPlayerCommand.RunAsync(Host.Services,
      new RedactPlayerInput { GameFlag = Game, NameFlag = "Cid", DryRunFlag = true }, TextWriter.Null);

    done.Should().BeTrue();
    (await SnapshotOf(Game))!.Player(Seeded.Cid)!.Name.Should().Be("Cid");
  }

  [Fact]
  public async Task Fail_a_game_still_in_play_unless_forced()
  {
    await Host.SeedGameAsync(Game, Seeded.Dealt);

    (await RedactPlayerCommand.RunAsync(Host.Services, new RedactPlayerInput { GameFlag = Game, NameFlag = "Cid" }, TextWriter.Null))
      .Should().BeFalse();
    (await RedactPlayerCommand.RunAsync(Host.Services,
      new RedactPlayerInput { GameFlag = Game, NameFlag = "Cid", ForceFlag = true }, TextWriter.Null)).Should().BeTrue();
  }

  [Theory]
  [InlineData(0, "Cid")]
  [InlineData(Game, " ")]
  public async Task Ask_for_both_flags_and_change_nothing_without_them(int game, string name)
  {
    await SeedFinishedGameAsync();
    using var output = new StringWriter();

    (await RedactPlayerCommand.RunAsync(Host.Services, new RedactPlayerInput { GameFlag = game, NameFlag = name }, output))
      .Should().BeFalse();

    output.ToString().Should().Contain("--game").And.Contain("--name");
    (await SnapshotOf(Game))!.Player(Seeded.Cid)!.Name.Should().Be("Cid");
  }

  [Fact]
  public async Task Delete_the_note_given_by_its_id()
  {
    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new SubmitFeedback("please forget me")).ToUrl("/api/feedback");
      s.StatusCodeShouldBeOk();
    });
    var id = (await result.ReadAsJsonAsync<SubmitFeedbackResponse>())!.FeedbackId;

    (await RemoveFeedbackCommand.RunAsync(Host.Services, new RemoveFeedbackInput { IdFlag = id.ToString() }, TextWriter.Null))
      .Should().BeTrue();
    (await RemoveFeedbackCommand.RunAsync(Host.Services, new RemoveFeedbackInput { IdFlag = id.ToString() }, TextWriter.Null))
      .Should().BeFalse("it is gone");
  }

  [Fact]
  public async Task Ask_for_an_id_that_is_a_guid()
  {
    using var output = new StringWriter();

    (await RemoveFeedbackCommand.RunAsync(Host.Services, new RemoveFeedbackInput { IdFlag = "not-an-id" }, output)).Should().BeFalse();

    output.ToString().Should().Contain("--id");
  }
}
