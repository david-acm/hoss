using Hoss.Features.LeaveGame;
using Hoss.Tests.Telemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Hoss.Tests.Features.LeaveGame;

/// <summary>The one setting for how long a player may be away, as the owner may write it (docs/away.md): never a throw.</summary>
public class AwayTimeShould
{
  [Theory]
  [InlineData(null, 10)]
  [InlineData(" ", 10)]
  [InlineData("1", 1)]
  [InlineData(" 20 ", 20)]
  [InlineData("300", 300)]
  [InlineData("0", 0)]
  public void Be_the_whole_seconds_written_and_10_when_unset(string? written, int seconds) =>
    AwayTime.From(written).Should().Be((seconds, null));

  [Theory]
  [InlineData("ten")]
  [InlineData("-1")]
  [InlineData("2.5")]
  [InlineData("301")]
  public void Be_10_seconds_and_say_why_when_it_cannot_be_used(string written)
  {
    var (seconds, problem) = AwayTime.From(written);

    seconds.Should().Be(AwayTime.Default).And.Be(10);
    problem.Should().Contain("Hoss:AwaySeconds").And.NotContain(written, "the log never repeats what was typed");
  }

  [Fact]
  public void Follow_a_change_without_a_restart_and_be_none_at_0()
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
    var log = new RecordingLogger<AwayTime>();
    var time = new AwayTime(configuration, log);
    time.Limit.Should().Be(TimeSpan.FromSeconds(10));

    configuration[AwayTime.Key] = "20";
    time.Limit.Should().Be(TimeSpan.FromSeconds(20));

    configuration[AwayTime.Key] = "0";
    time.Limit.Should().BeNull("0 switches it off");
    log.Entries.Should().BeEmpty();

    configuration[AwayTime.Key] = "ten";
    time.Limit.Should().Be(TimeSpan.FromSeconds(10));
    log.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Warning);
  }
}
