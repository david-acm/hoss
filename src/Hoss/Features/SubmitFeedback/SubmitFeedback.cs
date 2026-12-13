using Hoss.Domain;

namespace Hoss.Features.SubmitFeedback;

/// <summary>
/// The body of <c>POST /api/feedback</c>: the text the player typed, the category they picked (Other when
/// none), and the context the UI fills in. Nothing identifies the player: no name, no seat.
/// </summary>
public record SubmitFeedback(
  string? Message,
  FeedbackCategory? Category = null,
  string? Page = null,
  int? GameId = null,
  GameStage? Stage = null,
  string? Theme = null,
  string? Viewport = null,
  string? UserAgent = null);
