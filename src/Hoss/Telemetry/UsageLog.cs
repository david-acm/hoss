using Hoss.Features.Usage;
using Microsoft.Extensions.Logging;

namespace Hoss.Telemetry;

/// <summary>
/// One structured line per usage event the UI reports (<c>POST /api/usage</c>): <c>Usage</c> (the event's name from the
/// fixed list), <c>VisitId</c> and, for a flag seen, <c>Flag</c>. Never stored; the telemetry's log processor makes it the
/// customEvent <c>Hoss.&lt;Usage&gt;</c> (docs/telemetry.md).
/// </summary>
public sealed partial class UsageLog
{
  public static void Write(ILogger<UsageLog> log, SendUsage usage)
  {
    if (usage.Flag is { } flag)
      FlagSeen(log, usage.Event.ToString(), flag, usage.VisitId);
    else
      Used(log, usage.Event.ToString(), usage.VisitId);
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Usage {Usage} in visit {VisitId}")]
  private static partial void Used(ILogger logger, string usage, Guid visitId);

  [LoggerMessage(Level = LogLevel.Information, Message = "Usage {Usage} {Flag} in visit {VisitId}")]
  private static partial void FlagSeen(ILogger logger, string usage, string flag, Guid visitId);
}
