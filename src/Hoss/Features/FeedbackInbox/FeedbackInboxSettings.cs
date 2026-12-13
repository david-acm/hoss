namespace Hoss.Features.FeedbackInbox;

/// <summary>The <c>Feedback</c> configuration section (<c>Feedback__InboxKey</c> in the container's environment).</summary>
public sealed class FeedbackInboxSettings
{
  public const string Section = "Feedback";

  /// <summary>The inbox page (Hoss.Ui), which the host answers with a 404 while the inbox is off.</summary>
  public const string PagePath = "/feedback-inbox";

  /// <summary>The owner's inbox key; null, or shorter than <see cref="InboxKey.MinLength"/>, keeps the inbox off.</summary>
  public string? InboxKey { get; set; }
}
