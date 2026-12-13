using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging;
using Wolverine.Http;
using Wolverine.Polecat;

namespace Hoss.Features.SubmitFeedback;

public static class SubmitFeedbackEndpoint
{
  // Each submission starts its own stream; there is no aggregate to load, so nothing touches a game.
  [WolverinePost("/api/feedback")]
  public static (Results<Ok<SubmitFeedbackResponse>, ProblemHttpResult>, IPolecatOp?) Post(SubmitFeedback command, ILogger<Rejection> log)
  {
    var feedbackId = Guid.NewGuid();
    var events = SubmitFeedbackDecider.Decide(command, feedbackId);
    if (Rejection.From(events, command.GameId ?? 0, log) is { } problem)
      return (problem, null);

    return (TypedResults.Ok(new SubmitFeedbackResponse(feedbackId)),
      PolecatOps.StartStream(FeedbackEvents.StreamKeyFor(feedbackId), [.. events]));
  }
}
