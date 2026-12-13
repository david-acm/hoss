namespace Hoss.Domain;

// Feedback is not part of a game: each submission is its own append-only stream ("feedback-{id}") with no
// aggregate and no snapshot. Type names must stay unique across all events (Polecat's alias is the
// snake_cased type name). Never change a stored V1 record: add a V2 next to it.
public static class FeedbackEvents
{
  public static class V1
  {
    /// <summary>
    /// A player sent feedback from the app. <paramref name="Message"/> is the free text they typed (trimmed);
    /// the rest is the context the UI filled in: the page path (no query), the game and its stage when they were
    /// at a table, the theme, the viewport (e.g. "390x844") and the browser's user agent. No name, no seat.
    /// </summary>
    public record FeedbackSubmitted(
      Guid FeedbackId,
      string Message,
      FeedbackCategory Category,
      string? Page,
      int? GameId,
      GameStage? Stage,
      string? Theme,
      string? Viewport,
      string? UserAgent);
  }

  public static string StreamKeyFor(Guid feedbackId) => $"feedback-{feedbackId}";
}
