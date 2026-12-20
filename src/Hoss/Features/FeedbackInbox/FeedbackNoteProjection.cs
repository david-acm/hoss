using JasperFx.Events;
using Polecat.Projections;
using static Hoss.Domain.FeedbackEvents;

namespace Hoss.Features.FeedbackInbox;

/// <summary>
/// Builds the inbox's <see cref="FeedbackNote"/> from its <c>feedback-{id}</c> stream, Inline (registered in
/// <see cref="CritterStack"/>). The note itself is a plain record the UI reads too, so the Polecat side lives here
/// (docs/decisions/0008-shared-contracts.md); the document and its table are the same as when the note built itself.
/// </summary>
public sealed class FeedbackNoteProjection : SingleStreamProjection<FeedbackNote, string>
{
  public FeedbackNoteProjection() => Name = nameof(FeedbackNote);

  public static FeedbackNote Create(IEvent<V1.FeedbackSubmitted> e) =>
    new(e.StreamKey!, e.Timestamp, e.Data.Message, e.Data.Category.ToString(), e.Data.Page, e.Data.GameId, e.Data.Stage, e.Data.Theme,
      e.Data.Viewport, e.Data.UserAgent);

  public static FeedbackNote Create(IEvent<V2.FeedbackSubmittedV2> e) =>
    new(e.StreamKey!, e.Timestamp, e.Data.Message, e.Data.Category.ToString(), e.Data.Page, e.Data.GameId, e.Data.Stage, e.Data.Theme,
      e.Data.Viewport, e.Data.UserAgent, e.Data.VisitId);
}
