using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Hoss.Web;

public sealed class HossLogProcessor : BaseProcessor<LogRecord>
{
  public override void OnEnd(LogRecord data) => throw new NotImplementedException();
}
