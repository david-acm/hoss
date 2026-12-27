using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.SubmitFeedback;

public static class SubmitFeedbackEndpoint
{
  // Each submission starts its own stream; there is no aggregate to load, so nothing touches a game.
  [WolverinePost("/api/feedback")]
  public static (Results<Ok<SubmitFeedbackResponse>, Rejected>, IPolecatOp?) Post(SubmitFeedback command)
  {
    var feedbackId = Guid.NewGuid();
    var events = SubmitFeedbackDecider.Decide(command, feedbackId);
    if (Rejected.From(events, command.GameId ?? 0) is { } rejected)
      return (rejected, null);

    return (TypedResults.Ok(new SubmitFeedbackResponse(feedbackId)),
      PolecatOps.StartStream(FeedbackEvents.StreamKeyFor(feedbackId), [.. events]));
  }
}
