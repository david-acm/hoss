using Hoss.Domain;
using JasperFx.Events;
using static Hoss.Domain.FeedbackEvents;

namespace Hoss.Features.FeedbackInbox;

/// <summary>
/// One submitted note as the inbox lists it: a Polecat Inline snapshot of its <c>feedback-{id}</c> stream (registered in
/// <see cref="CritterStack"/>), written in the same transaction as the event. <see cref="SubmittedAt"/> is the event's
/// own timestamp, so the inbox pages newest first over an indexed column instead of scanning the event table.
/// <see cref="Category"/> is the category's name, as the event stores it: Polecat's LINQ compares an enum member as a
/// number, so a <see cref="FeedbackCategory"/> here could not be filtered on.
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
  string? UserAgent)
{
  public static FeedbackNote Create(IEvent<V1.FeedbackSubmitted> e) =>
    new(e.StreamKey!, e.Timestamp, e.Data.Message, e.Data.Category.ToString(), e.Data.Page, e.Data.GameId, e.Data.Stage, e.Data.Theme,
      e.Data.Viewport, e.Data.UserAgent);
}
