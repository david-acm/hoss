using Alba;
using Hoss.Features.GetAppVersion;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.Logging;

namespace Hoss.WebTests.Slices;

public sealed class GetAppVersionShould(AppFixture fixture) : IntegrationTest(fixture)
{
  /// <summary>
  /// Issue #414: the fixture sets Recommended 1.3.0 and Mandatory 1.1.0, both above the newest App Store version
  /// (<see cref="AppVersionCeiling.Released"/>, 1.0.1), so neither reaches the app and each is logged at most once per value,
  /// however often the app asks (a read in an earlier test may already have logged it).
  /// </summary>
  [Fact]
  public async Task Leave_out_versions_above_the_newest_app_store_release_and_warn_once()
  {
    AppVersionCeiling.Released.Should().Be("1.0.1", "the fixture's thresholds are chosen above it");

    for (var read = 0; read < 2; read++)
    {
      var result = await Host.Scenario(s =>
      {
        s.Get.Url(AppVersionPolicy.Route);
        s.StatusCodeShouldBeOk();
      });

      var policy = await result.ReadAsJsonAsync<AppVersionPolicy>();
      policy.Should().NotBeNull();
      policy!.Recommended.Should().BeNull();
      policy.Mandatory.Should().BeNull();
    }

    Logs.For<AppVersionCeiling>().Where(e => e.Level == LogLevel.Warning)
      .GroupBy(e => $"{e.Properties["Key"]}")
      .Should().OnlyContain(key => key.Count() == 1);
  }
}
