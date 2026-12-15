using Hoss.Domain;

namespace Hoss.Features.SubmitFeedback;

/// <summary>
/// The body of <c>POST /api/feedback</c>: the text the player typed, the category they picked (Other when
/// none), and the context the UI fills in. Nothing identifies the player: no name, no seat. <paramref name="VisitId"/> is
/// the random id of the visit it was sent from (<see cref="Usage.Visit"/>), which ties the note to that visit's telemetry.
/// </summary>
public record SubmitFeedback(
  string? Message,
  FeedbackCategory? Category = null,
  string? Page = null,
  int? GameId = null,
  GameStage? Stage = null,
  string? Theme = null,
  string? Viewport = null,
  string? UserAgent = null,
  Guid? VisitId = null)
{
  /// <summary>The most a message may hold once trimmed (the form counts down to it; the decider rejects longer).</summary>
  public const int MaxMessageLength = 1000;

  /// <summary>Context strings (page, theme, viewport, user agent) are clipped to this; they are filled in by the app, not typed.</summary>
  public const int MaxContextLength = 512;
}
