using Hoss.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Hoss.Features;

/// <summary>Validation-as-events at the HTTP edge: the first <see cref="IHossError"/> becomes a 400.</summary>
public sealed class Rejection
{
  private Rejection() { }

  public static ProblemHttpResult? From(IReadOnlyList<object> events) =>
    events.OfType<IHossError>().FirstOrDefault() is { } error
      ? TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: error.GetType().Name, detail: error.ToString())
      : null;
}
