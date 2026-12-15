using Hoss.Features.Usage;
using Microsoft.Extensions.Logging;

namespace Hoss.Telemetry;

public sealed class UsageLog
{
  public static void Write(ILogger<UsageLog> log, SendUsage usage) => throw new NotImplementedException();
}
