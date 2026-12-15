using Hoss.Features.GetFeatures;
using Hoss.Features.Usage;
using Hoss.Telemetry;
using Microsoft.Extensions.Logging;

namespace Hoss.Tests.Telemetry;

/// <summary>One structured line per usage event: the name, the visit and the flag; App Insights makes it a customEvent.</summary>
public class UsageLogShould
{
  private readonly RecordingLogger<UsageLog> _log = new();

  [Fact]
  public void Log_the_event_with_its_visit()
  {
    var visit = Guid.NewGuid();

    UsageLog.Write(_log, new SendUsage(visit, UsageEvent.LearnSkipped));

    var entry = _log.Entries.Should().ContainSingle().Subject;
    entry.Level.Should().Be(LogLevel.Information);
    entry.Properties.Should().Contain("Usage", "LearnSkipped").And.Contain("VisitId", visit);
  }

  [Fact]
  public void Log_the_flag_a_visit_saw()
  {
    UsageLog.Write(_log, new SendUsage(Guid.NewGuid(), UsageEvent.FlagOn, HossFeatures.BidHint));

    _log.Entries.Should().ContainSingle().Which.Properties.Should()
      .Contain("Usage", "FlagOn").And.Contain("Flag", HossFeatures.BidHint);
  }
}
