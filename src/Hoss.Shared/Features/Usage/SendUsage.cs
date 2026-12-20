namespace Hoss.Features.Usage;

/// <summary>
/// The body of <c>POST /api/usage</c>: one <see cref="UsageEvent"/> of the visit <paramref name="VisitId"/> (the random id
/// the UI makes for each page load or app launch, <see cref="Visit"/>). <paramref name="Flag"/> is a feature flag's name
/// (one of <c>HossFeatures</c>) for <see cref="UsageEvent.FlagOn"/> and <see cref="UsageEvent.FlagOff"/>, and nothing
/// for the others. No seat token, no name, no free text: it is logged, never stored.
/// </summary>
public record SendUsage(Guid VisitId, UsageEvent Event, string? Flag = null)
{
  /// <summary>The route.</summary>
  public const string Route = "/api/usage";
}
