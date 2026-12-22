using Hoss.Features.GetAppVersion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hoss.Tests.Features.GetAppVersion;

public sealed class AppVersionShould
{
  [Theory]
  [InlineData("1.2.0", "1.2.0", null)]
  [InlineData("1.3.0", "1.2.0", "1.0.0")]
  [InlineData("1.10.0", "1.2.0", "1.9.9")]
  [InlineData("1.2", "1.2.0", "1.2.0.0")]
  [InlineData("v1.2.0", "1.2", "1.1.9")]
  [InlineData("1.0.0", null, null)]
  public void Report_none_when_installed_version_meets_or_exceeds_thresholds(string installed, string? recommended, string? mandatory) =>
    AppVersion.Evaluate(installed, new AppVersionPolicy(recommended, mandatory)).Should().Be(AppUpdateKind.None);

  [Theory]
  [InlineData("1.1.0", "1.2.0", null)]
  [InlineData("1.1.0", "1.2.0", "1.0.0")]
  [InlineData("1.2.0", "1.10.0", "1.2.0")]
  [InlineData("1.2", "1.2.1", "1.2")]
  [InlineData("1.2.3.0", "1.2.3.1", "1.2.3")]
  public void Report_recommended_when_below_recommended_and_at_or_above_mandatory(string installed, string recommended, string? mandatory) =>
    AppVersion.Evaluate(installed, new AppVersionPolicy(recommended, mandatory)).Should().Be(AppUpdateKind.Recommended);

  [Theory]
  [InlineData("1.0.0", null, "1.1.0")]
  [InlineData("1.0.0", "1.2.0", "1.1.0")]
  [InlineData("1.0.0", "1.0.0", "1.1.0")]
  [InlineData("1.2.0", "1.5.0", "1.10.0")]
  [InlineData("1.0", "1.2", "1.0.1")]
  public void Report_mandatory_when_below_mandatory_regardless_of_recommended(string installed, string? recommended, string mandatory) =>
    AppVersion.Evaluate(installed, new AppVersionPolicy(recommended, mandatory)).Should().Be(AppUpdateKind.Mandatory);

  [Theory]
  [InlineData(null, "1.2.0", "1.1.0")]
  [InlineData("", "1.2.0", "1.1.0")]
  [InlineData("not-a-version", "1.2.0", "1.1.0")]
  [InlineData("1..2", "1.2.0", "1.1.0")]
  [InlineData("1.2.3.4.5", "1.2.0", "1.1.0")]
  [InlineData("1.0.0", "bad", "also-bad")]
  public void Fail_open_on_missing_or_malformed_versions(string? installed, string? recommended, string? mandatory) =>
    AppVersion.Evaluate(installed, new AppVersionPolicy(recommended, mandatory)).Should().Be(AppUpdateKind.None);

  [Fact]
  public void Fail_open_when_policy_is_null() =>
    AppVersion.Evaluate("1.0.0", null).Should().Be(AppUpdateKind.None);

  [Fact]
  public void Still_evaluate_recommended_when_mandatory_is_malformed() =>
    AppVersion.Evaluate("1.0.0", new AppVersionPolicy("1.2.0", "invalid")).Should().Be(AppUpdateKind.Recommended);

  [Theory]
  [InlineData("1.3", "1.3.0", true)]
  [InlineData("v1.3.0", "1.3.0.0", true)]
  [InlineData("1.3.0", "1.4.0", false)]
  [InlineData(null, "1.3.0", false)]
  [InlineData("bad", "bad", false)]
  public void Compare_version_equality_by_numeric_segments(string? left, string? right, bool expected) =>
    AppVersion.SameVersion(left, right).Should().Be(expected);

  [Fact]
  public void Endpoint_reads_trimmed_thresholds_and_normalizes_blank_to_null()
  {
    var configured = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?>
      {
        [AppVersionPolicy.RecommendedKey] = " 1.0 ",
        [AppVersionPolicy.MandatoryKey] = "   ",
      })
      .Build();

    var policy = GetAppVersionEndpoint.Get(configured, new AppVersionCeiling(NullLogger<AppVersionCeiling>.Instance));

    policy.Recommended.Should().Be("1.0");
    policy.Mandatory.Should().BeNull();
  }
}
