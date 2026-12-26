using Hoss.Domain;
using Hoss.Features.PlaceBid;
using Hoss.Tests.Telemetry;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Hoss.Tests.Features.PlaceBid;

/// <summary>The one setting for the time to answer a Hoss, as the owner may write it (docs/hoss-answer-time.md): never a throw.</summary>
public class HossAnswerTimeShould
{
  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData(" ")]
  public void Be_3_seconds_when_unset(string? written) =>
    Accepted(written).Should().Be(3);

  [Theory]
  [InlineData("1", 1)]
  [InlineData(" 8 ", 8)]
  [InlineData("30", 30)]
  public void Be_the_whole_seconds_written(string written, int seconds) =>
    Accepted(written).Should().Be(seconds);

  [Fact]
  public void Be_no_limit_when_0() =>
    Accepted("0").Should().Be(0);

  [Theory]
  [InlineData("ten")]
  [InlineData("-1")]
  [InlineData("2.5")]
  [InlineData("31")]
  [InlineData("99999999999")]
  public void Be_3_seconds_and_say_why_when_it_cannot_be_used(string written)
  {
    var (seconds, problem) = HossAnswerTime.From(written);

    seconds.Should().Be(BidRules.HossAnswerSeconds).And.Be(3);
    problem.Should().Contain("Hoss:HossAnswerSeconds").And.NotContain(written, "the log never repeats what was typed");
  }

  private static int Accepted(string? written)
  {
    var (seconds, problem) = HossAnswerTime.From(written);
    problem.Should().BeNull();
    return seconds;
  }

  [Fact]
  public async Task Follow_a_change_without_a_restart_and_log_it_once()
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
    var log = new RecordingLogger<HossAnswerTime>();
    using var time = new HossAnswerTime(configuration, log);
    await time.StartAsync(CancellationToken.None);
    time.Seconds.Should().Be(3);
    log.Entries.Should().BeEmpty("nothing is set");

    configuration[HossAnswerTime.Key] = "8";
    configuration.Reload();
    configuration.Reload();

    time.Seconds.Should().Be(8);
    log.Entries.Should().ContainSingle();

    configuration[HossAnswerTime.Key] = "ten";
    configuration.Reload();

    time.Seconds.Should().Be(3);
    log.Entries.Should().HaveCount(2);
    log.Entries[^1].Level.Should().Be(LogLevel.Warning);
  }
}
