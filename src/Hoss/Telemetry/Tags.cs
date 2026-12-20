namespace Hoss.Telemetry;

/// <summary>The span tags Hoss adds to its traces (docs/telemetry.md).</summary>
public static class Tags
{
  /// <summary>The game's code, on request spans with a <c>{gameId}</c> route value and on the push and bot handlers.</summary>
  public const string GameId = "hoss.game_id";

  /// <summary>The visit (<see cref="VisitScope"/>), on request spans whose caller sent one.</summary>
  public const string VisitId = "hoss.visit_id";

  /// <summary>OpenTelemetry's session id, which Application Insights reads as <c>session_Id</c>: the visit.</summary>
  public const string SessionId = "session.id";
}
