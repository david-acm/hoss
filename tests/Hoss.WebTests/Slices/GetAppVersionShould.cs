using Alba;
using Hoss.Features.GetAppVersion;
using Hoss.WebTests.Harness;

namespace Hoss.WebTests.Slices;

public sealed class GetAppVersionShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Return_configured_recommended_and_mandatory_ios_versions()
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url(AppVersionPolicy.Route);
      s.StatusCodeShouldBeOk();
    });

    var policy = await result.ReadAsJsonAsync<AppVersionPolicy>();
    policy.Should().NotBeNull();
    policy!.Recommended.Should().Be("1.3.0");
    policy.Mandatory.Should().Be("1.1.0");
  }
}
