using System.Diagnostics;
using OpenTelemetry;

namespace Hoss.Web;

/// <summary>
/// Leaves the routine background database polling out of Application Insights (docs/telemetry.md#cost): Wolverine and
/// Polecat ask the database for work around the clock, and those spans alone were over half of what production sent, near
/// the workspace's daily cap. A span is left out when it is a SQL call nothing asked for (no parent span), or
/// Wolverine's node check or a SQL call it made; and only when it was quick and did not fail. A SQL call made for a
/// request, a push or a bot's turn has that as its parent and always stays.
/// </summary>
/// <remarks>Registered before the distro, so it runs ahead of the exporter, which skips a span that is not recorded.</remarks>
public sealed class BackgroundSqlProcessor : BaseProcessor<Activity>
{
  /// <summary>A background call this slow is kept: it says the database is struggling.</summary>
  public static readonly TimeSpan Slow = TimeSpan.FromMilliseconds(250);

  /// <summary>Wolverine's span for its check of which node runs what, every few seconds.</summary>
  public const string NodeCheck = "wolverine_node_assignments";

  public override void OnEnd(Activity data)
  {
    if (IsBackground(data) && data.Status != ActivityStatusCode.Error && data.Duration < Slow)
      data.ActivityTraceFlags &= ~ActivityTraceFlags.Recorded;
  }

  private static bool IsBackground(Activity span) =>
    span.OperationName == NodeCheck
    || (IsSql(span) && (span.ParentSpanId == default || span.Parent?.OperationName == NodeCheck));

  // The SQL client instrumentation's tag, by its old and its current name.
  private static bool IsSql(Activity span) =>
    span.Kind == ActivityKind.Client && (span.GetTagItem("db.system") ?? span.GetTagItem("db.system.name")) is not null;
}
