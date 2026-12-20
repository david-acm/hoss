using Hoss.Domain;
using Hoss.Features.SubmitFeedback;
using static Hoss.Domain.FeedbackEvents;
using Command = Hoss.Features.SubmitFeedback.SubmitFeedback;

namespace Hoss.Tests.Features.SubmitFeedback;

public class SubmitFeedbackDeciderShould
{
  private static readonly Guid Id = new("6f1c2a4e-0000-4000-8000-000000000001");

  private static readonly Guid VisitId = new("0b7e5c1d-0000-4000-8000-0000000000aa");

  [Fact]
  public void Record_the_trimmed_message_with_its_category_and_context() =>
    SubmitFeedbackDecider.Decide(
        new Command("  The bid pad is hard to reach  ", FeedbackCategory.Bug, "/games/123456/play", 123456,
          GameStage.Bidding, "neon", "390x844", "Mozilla/5.0", VisitId),
        Id)
      .Should().Equal(new V2.FeedbackSubmittedV2(Id, "The bid pad is hard to reach", FeedbackCategory.Bug,
        "/games/123456/play", 123456, GameStage.Bidding, "neon", "390x844", "Mozilla/5.0", VisitId));

  [Fact]
  public void File_feedback_without_a_category_or_context_under_Other() =>
    SubmitFeedbackDecider.Decide(new Command("Love it"), Id)
      .Should().Equal(new V2.FeedbackSubmittedV2(Id, "Love it", FeedbackCategory.Other, null, null, null, null, null, null, null));

  [Fact]
  public void Drop_an_empty_visit_id() =>
    SubmitFeedbackDecider.Decide(new Command("Hi", VisitId: Guid.Empty), Id)
      .Should().ContainSingle().Which.Should().BeOfType<V2.FeedbackSubmittedV2>().Which.VisitId.Should().BeNull();

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("   \n ")]
  public void Reject_feedback_with_no_text(string? message) =>
    SubmitFeedbackDecider.Decide(new Command(message), Id).Should().Equal(new FeedbackMessageRequired());

  [Fact]
  public void Reject_a_message_longer_than_the_limit() =>
    SubmitFeedbackDecider.Decide(new Command(new string('a', 1001)), Id)
      .Should().Equal(new FeedbackMessageTooLong(1001, 1000));

  [Fact]
  public void Accept_a_message_at_the_limit_once_trimmed() =>
    SubmitFeedbackDecider.Decide(new Command($"  {new string('a', 1000)}  "), Id)
      .Should().ContainSingle().Which.Should().BeOfType<V2.FeedbackSubmittedV2>()
      .Which.Message.Should().HaveLength(1000);

  [Fact]
  public void Clip_overlong_context_and_drop_blank_context()
  {
    var submitted = SubmitFeedbackDecider.Decide(new Command("Hi", UserAgent: new string('u', 2000), Theme: "  "), Id)
      .Should().ContainSingle().Which.Should().BeOfType<V2.FeedbackSubmittedV2>().Subject;

    submitted.UserAgent.Should().HaveLength(SubmitFeedbackDecider.MaxContextLength);
    submitted.Theme.Should().BeNull();
  }
}
