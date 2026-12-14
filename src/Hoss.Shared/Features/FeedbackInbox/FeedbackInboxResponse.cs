namespace Hoss.Features.FeedbackInbox;

/// <summary>One page of the inbox, newest first: <see cref="Total"/> notes match the filter, <see cref="PageSize"/> per page.</summary>
public record FeedbackInboxResponse(IReadOnlyList<FeedbackNote> Notes, int Page, int PageSize, int Total);
