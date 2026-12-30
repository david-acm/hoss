using Hoss.Features.GetAppVersion;
using Hoss.Tests.Telemetry;
using Microsoft.Extensions.Logging;

namespace Hoss.Tests.Features.GetAppVersion;

/// <summary>
/// Issue #414: a threshold above the newest App Store version is ignored and logged once, so a mistyped
/// <c>Hoss:IosVersion:Mandatory</c> can't lock every player out.
/// </summary>
public sealed class AppVersionCeilingShould
{
  private readonly RecordingLogger<AppVersionCeiling> _log = new();

  private AppVersionCeiling Ceiling() => new(_log);

  private IEnumerable<(LogLevel Level, IReadOnlyDictionary<string, object?> Properties)> Warnings =>
    _log.Entries.Where(e => e.Level == LogLevel.Warning);

  [Fact]
  public void Know_a_released_version_that_parses() =>
    AppVersion.TryParse(AppVersionCeiling.Released, out _).Should().BeTrue();

  [Fact]
  public void Drop_a_mandatory_version_above_the_released_one_and_warn_once()
  {
    var ceiling = Ceiling();

    var first = ceiling.Apply(new AppVersionPolicy(null, "1.1"));
    var second = ceiling.Apply(new AppVersionPolicy(null, "1.1"));

    first.Mandatory.Should().BeNull();
    second.Mandatory.Should().BeNull();
    var warning = Warnings.Should().ContainSingle().Subject;
    warning.Properties["Key"].Should().Be(AppVersionPolicy.MandatoryKey);
    warning.Properties["Configured"].Should().Be("1.1");
    warning.Properties["Released"].Should().Be(AppVersionCeiling.Released);
  }

  [Fact]
  public void Drop_a_recommended_version_above_the_released_one_too()
  {
    var policy = Ceiling().Apply(new AppVersionPolicy("1.0.3", null));

    policy.Recommended.Should().BeNull();
    Warnings.Should().ContainSingle().Which.Properties["Key"].Should().Be(AppVersionPolicy.RecommendedKey);
  }

  [Fact]
  public void Warn_again_when_the_value_changes()
  {
    var ceiling = Ceiling();

    ceiling.Apply(new AppVersionPolicy(null, "1.1"));
    ceiling.Apply(new AppVersionPolicy(null, "2.0"));

    Warnings.Select(w => w.Properties["Configured"]).Should().Equal("1.1", "2.0");
  }

  [Theory]
  [InlineData("1.0.2", "1.0.2")]
  [InlineData("1.0.1", "1.0.1")]
  [InlineData("1.0", "1.0")]
  [InlineData("1.0.0", "0.9")]
  [InlineData(null, "1")]
  [InlineData("0.9", null)]
  public void Keep_versions_at_or_below_the_released_one_as_today(string? recommended, string? mandatory)
  {
    var configured = new AppVersionPolicy(recommended, mandatory);

    Ceiling().Apply(configured).Should().Be(configured);
    _log.Entries.Should().BeEmpty();
  }

  [Fact]
  public void Pass_a_malformed_version_through_for_the_app_to_ignore()
  {
    var configured = new AppVersionPolicy("next", "1..1");

    Ceiling().Apply(configured).Should().Be(configured);
    _log.Entries.Should().BeEmpty();
  }

  [Theory]
  [InlineData("1.0", "1.0", "1.0")]
  [InlineData("0.9.9", "1.0", "0.9.9")]
  [InlineData("1.0.1", "1.0", null)]
  [InlineData("1.10", "1.9", null)]
  [InlineData("v1.1", "1.0", null)]
  [InlineData(null, "1.0", null)]
  [InlineData("bad", "1.0", "bad")]
  public void Cap_a_threshold_at_a_ceiling(string? threshold, string ceiling, string? expected) =>
    AppVersion.AtMost(threshold, ceiling).Should().Be(expected);
}
