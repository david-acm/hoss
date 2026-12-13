using Hoss.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Polecat;
using Wolverine.Http;

namespace Hoss.Features.FeedbackInbox;

public static class FeedbackInboxEndpoint
{
  public const int PageSize = 50;

  /// <summary>
  /// The owner's inbox: the submitted notes, newest first, <see cref="PageSize"/> a page, optionally of one category.
  /// Without the right key (or with the inbox off) it is a bare 404, like a route that does not exist: no body, no log.
  /// </summary>
  [WolverineGet("/api/feedback")]
  public static Task<Results<Ok<FeedbackInboxResponse>, NotFound>> Get(int? page, FeedbackCategory? category,
    [FromHeader(Name = InboxKey.Header)] string? key, IOptions<FeedbackInboxSettings> settings, IQuerySession session,
    CancellationToken ct) => throw new NotImplementedException();
}
