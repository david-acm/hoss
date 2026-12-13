namespace Hoss.Features.SubmitFeedback;

public static class SubmitFeedbackDecider
{
  public const int MaxMessageLength = 1000;

  public const int MaxContextLength = 512;

  public static IReadOnlyList<object> Decide(SubmitFeedback command, Guid feedbackId) => throw new NotImplementedException();
}
