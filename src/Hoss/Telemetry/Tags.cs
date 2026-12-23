namespace Hoss.Telemetry;

/// <summary>The span tags Hoss adds to its traces (docs/telemetry.md).</summary>
public static class Tags
{
  /// <summary>The game's code, on request spans with a <c>{gameId}</c> route value and on the push and bot handlers.</summary>
  public const string GameId = "hoss.game_id";

  /// <summary>The visit (<see cref="VisitScope"/>), on request spans whose caller sent one.</summary>
  public const string VisitId = "hoss.visit_id";

  /// <summary>
  /// The device (<see cref="Features.Usage.Device"/>): OpenTelemetry's pseudonymous user id, which the Azure Monitor
  /// exporter reads as Application Insights' <c>user_Id</c>.
  /// </summary>
  public const string UserId = "enduser.pseudo.id";

  /// <summary>
  /// The session id the Azure Monitor exporter reads as Application Insights' <c>session_Id</c>: the visit. Not
  /// OpenTelemetry's <c>session.id</c>, which the exporter keeps as a plain custom dimension, so <c>session_Id</c> was empty.
  /// </summary>
  public const string SessionId = "microsoft.session.id";
}
