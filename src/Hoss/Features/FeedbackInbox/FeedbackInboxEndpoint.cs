using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Polecat;
using Polecat.Linq;
using Wolverine.Http;

namespace Hoss.Features.FeedbackInbox;

public static class FeedbackInboxEndpoint
{
  public const int PageSize = 50;

  /// <summary>
  /// The owner's inbox: the submitted notes, newest first, <see cref="PageSize"/> a page, optionally of one category.
  /// Without the right key (or with the inbox off) it is a bare 404, like a route that does not exist: no body, no log.
  /// The query values are read as text and parsed only after the key check, so a bad one tells a stranger nothing either.
  /// </summary>
  [WolverineGet("/api/feedback")]
  public static async Task<Results<Ok<FeedbackInboxResponse>, NotFound>> Get(string? page, string? category,
    [FromHeader(Name = InboxKey.Header)] string? key, IOptions<FeedbackInboxSettings> settings, IQuerySession session,
    CancellationToken ct)
  {
    if (!InboxKey.Opens(settings.Value.InboxKey, key))
      return TypedResults.NotFound();

    var number = int.TryParse(page, out var asked) ? Math.Max(asked, 1) : 1;
    var name = Enum.TryParse<FeedbackCategory>(category, ignoreCase: true, out var only) && Enum.IsDefined(only) ? only.ToString() : null;
    var notes = name is null ? session.Query<FeedbackNote>() : session.Query<FeedbackNote>().Where(n => n.Category == name);
    var total = await notes.CountAsync(ct);
    var shown = await notes
      .OrderByDescending(n => n.SubmittedAt).ThenByDescending(n => n.Id)
      .Skip((number - 1) * PageSize).Take(PageSize)
      .ToListAsync(ct);
    return TypedResults.Ok(new FeedbackInboxResponse(shown, number, PageSize, total));
  }
}
