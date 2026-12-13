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

    FeedbackNote.Create(submitted).Should().Be(new FeedbackNote(StreamKeyFor(Id), at, "Cards are tiny", FeedbackCategory.Bug,
      "/games/123456/play", 123456, GameStage.Playing, "neon", "390x844", "Mozilla/5.0"));
  }
}
