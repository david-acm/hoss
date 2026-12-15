using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using JasperFx.Events;
using static Hoss.Domain.FeedbackEvents;

namespace Hoss.Tests.Features.FeedbackInbox;

public class FeedbackNoteShould
{
  private static readonly Guid Id = new("6f1c2a4e-0000-4000-8000-000000000001");

  [Fact]
  public void Keep_the_note_its_context_and_when_it_was_sent()
  {
    var at = new DateTimeOffset(2026, 12, 13, 14, 5, 0, TimeSpan.Zero);
    var submitted = new Event<V1.FeedbackSubmitted>(new V1.FeedbackSubmitted(Id, "Cards are tiny", FeedbackCategory.Bug,
      "/games/123456/play", 123456, GameStage.Playing, "neon", "390x844", "Mozilla/5.0"))
    {
      StreamKey = StreamKeyFor(Id),
      Timestamp = at,
    };

    FeedbackNoteProjection.Create(submitted).Should().Be(new FeedbackNote(StreamKeyFor(Id), at, "Cards are tiny", "Bug",
      "/games/123456/play", 123456, GameStage.Playing, "neon", "390x844", "Mozilla/5.0"));
  }

  [Fact]
  public void Keep_the_visit_a_note_was_sent_from()
  {
    var at = new DateTimeOffset(2026, 12, 15, 9, 0, 0, TimeSpan.Zero);
    var visit = new Guid("0b7e5c1d-0000-4000-8000-0000000000aa");
    var submitted = new Event<V2.FeedbackSubmittedV2>(new V2.FeedbackSubmittedV2(Id, "Cards are tiny", FeedbackCategory.Bug,
      "/", null, null, "wood", "1280x800", "Mozilla/5.0", visit))
    {
      StreamKey = StreamKeyFor(Id),
      Timestamp = at,
    };

    FeedbackNoteProjection.Create(submitted).Should().Be(new FeedbackNote(StreamKeyFor(Id), at, "Cards are tiny", "Bug",
      "/", null, null, "wood", "1280x800", "Mozilla/5.0", visit));
  }
}
