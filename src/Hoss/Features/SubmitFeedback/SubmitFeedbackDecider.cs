using Hoss.Domain;
using static Hoss.Domain.FeedbackEvents;

namespace Hoss.Features.SubmitFeedback;

public static class SubmitFeedbackDecider
{
  /// <summary>The most a message may hold once trimmed.</summary>
  public const int MaxMessageLength = 1000;

  /// <summary>Context strings (page, theme, viewport, user agent) are clipped to this; they are filled in by the app, not typed.</summary>
  public const int MaxContextLength = 512;

  /// <summary>Records the feedback under <paramref name="feedbackId"/> (chosen at the endpoint), or says why it can't.</summary>
  public static IReadOnlyList<object> Decide(SubmitFeedback command, Guid feedbackId)
  {
    var message = command.Message?.Trim() ?? "";
    if (message.Length == 0)
      return [new FeedbackMessageRequired()];
    if (message.Length > MaxMessageLength)
      return [new FeedbackMessageTooLong(message.Length, MaxMessageLength)];

    return
    [
      new V1.FeedbackSubmitted(feedbackId, message, command.Category ?? FeedbackCategory.Other, Clip(command.Page),
        command.GameId, command.Stage, Clip(command.Theme), Clip(command.Viewport), Clip(command.UserAgent)),
    ];
  }

  private static string? Clip(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var trimmed && trimmed.Length > MaxContextLength ? trimmed[..MaxContextLength] : trimmed;
}
