using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.SubmitFeedback;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Polecat.Linq;
using static Hoss.Domain.FeedbackEvents;

namespace Hoss.WebTests.Slices;

public class SubmitFeedbackShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private static readonly Guid Visit = new("0b7e5c1d-0000-4000-8000-0000000000aa");

  [Fact]
  public async Task Start_a_feedback_stream_of_its_own_and_return_its_id()
  {
    var gameId = await Host.CreateGameAsync();

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new SubmitFeedback(" Cards are tiny ", FeedbackCategory.Bug, "/games/1/play", gameId, GameStage.Lobby,
        "wood", "390x844", "Mozilla/5.0", Visit)).ToUrl("/api/feedback");
      s.StatusCodeShouldBeOk();
    });

    var feedbackId = (await result.ReadAsJsonAsync<SubmitFeedbackResponse>())!.FeedbackId;
    (await FeedbackEventsOf(feedbackId)).Should().Equal(new V2.FeedbackSubmittedV2(feedbackId, "Cards are tiny",
      FeedbackCategory.Bug, "/games/1/play", gameId, GameStage.Lobby, "wood", "390x844", "Mozilla/5.0", Visit));
    (await EventsOf(gameId)).Should().HaveCount(1, "feedback never touches the game's stream");
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  [Fact]
  public async Task Need_no_seat_token_and_keep_none_that_comes_along()
  {
    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.WithRequestHeader(SeatToken.Header, "a-seat-token");
      s.Post.Json(new SubmitFeedback("Hello")).ToUrl("/api/feedback");
      s.StatusCodeShouldBeOk();
    });

    var feedbackId = (await result.ReadAsJsonAsync<SubmitFeedbackResponse>())!.FeedbackId;
    (await FeedbackEventsOf(feedbackId)).Should().Equal(
      new V2.FeedbackSubmittedV2(feedbackId, "Hello", FeedbackCategory.Other, null, null, null, null, null, null, null));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_store_nothing_for_an_empty_message()
  {
    var (result, _) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new SubmitFeedback("   ")).ToUrl("/api/feedback");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(FeedbackMessageRequired));
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    (await session.Events.QueryAllRawEvents().CountAsync()).Should().Be(0);
  }

  private async Task<IReadOnlyList<object>> FeedbackEventsOf(Guid feedbackId)
  {
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    var events = await session.Events.FetchStreamAsync(StreamKeyFor(feedbackId));
    return [.. events.Select(e => e.Data)];
  }
}
