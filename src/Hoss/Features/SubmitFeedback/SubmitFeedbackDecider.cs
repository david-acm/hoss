using Hoss.Domain;
using static Hoss.Domain.FeedbackEvents;

namespace Hoss.Features.SubmitFeedback;

public static class SubmitFeedbackDecider
{
  /// <inheritdoc cref="SubmitFeedback.MaxMessageLength"/>
  public const int MaxMessageLength = SubmitFeedback.MaxMessageLength;

  /// <inheritdoc cref="SubmitFeedback.MaxContextLength"/>
  public const int MaxContextLength = SubmitFeedback.MaxContextLength;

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
      new V2.FeedbackSubmittedV2(feedbackId, message, command.Category ?? FeedbackCategory.Other, Clip(command.Page),
        command.GameId, command.Stage, Clip(command.Theme), Clip(command.Viewport), Clip(command.UserAgent),
        command.VisitId is { } visit && visit != Guid.Empty ? visit : null),
    ];
  }

  private static string? Clip(string? value) =>
    string.IsNullOrWhiteSpace(value) ? null : value.Trim() is var trimmed && trimmed.Length > MaxContextLength ? trimmed[..MaxContextLength] : trimmed;
}
