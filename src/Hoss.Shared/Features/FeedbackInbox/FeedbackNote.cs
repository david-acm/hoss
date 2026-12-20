using Hoss.Domain;

namespace Hoss.Features.FeedbackInbox;

/// <summary>
/// One submitted note as the inbox lists it: a Polecat Inline snapshot of its <c>feedback-{id}</c> stream (built by the
/// server's <c>FeedbackNoteProjection</c>), written in the same transaction as the event. <see cref="SubmittedAt"/> is the event's
/// own timestamp, so the inbox pages newest first over an indexed column instead of scanning the event table.
/// <see cref="Category"/> is the category's name, as the event stores it: Polecat's LINQ compares an enum member as a
/// number, so a <see cref="FeedbackCategory"/> here could not be filtered on. <see cref="VisitId"/> is the visit it was
/// sent from (null for a note sent before visits were recorded, or by an app that does not send one).
/// </summary>
public sealed record FeedbackNote(
  string Id,
  DateTimeOffset SubmittedAt,
  string Message,
  string Category,
  string? Page,
  int? GameId,
  GameStage? Stage,
  string? Theme,
  string? Viewport,
  string? UserAgent,
  Guid? VisitId = null);
