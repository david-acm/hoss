using Alba;
using Hoss.Features.GetFeatures;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.WebTests.Slices;

/// <summary>
/// <c>GET /api/features</c>, what the iOS app reads (docs/feature-flags.md): every flag of <see cref="HossFeatures"/> and
/// nothing else, each as configured (the harness switches Music off and HardBot on through the <c>FeatureManagement</c>
/// section, as App Configuration would) or at its default when unset. The web page reads the same values in-process.
/// </summary>
public class GetFeaturesShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private async Task<Dictionary<string, bool>> ReadAsync()
  {
    var result = await Host.Scenario(s =>
    {
      s.Get.Url(HossFeatures.Route);
      s.StatusCodeShouldBeOk();
    });
    return (await result.ReadAsJsonAsync<Dictionary<string, bool>>())!;
  }

  [Fact]
  public async Task Answer_every_flag_as_configured_or_at_its_default()
  {
    var flags = await ReadAsync();

    flags.Keys.Should().BeEquivalentTo(HossFeatures.Defaults.Keys, "the flags' names and nothing else");
    flags[HossFeatures.Music].Should().BeFalse("switched off in configuration");
    flags[HossFeatures.HardBot].Should().BeTrue("switched on in configuration");
    flags[HossFeatures.ThemeSounds].Should().BeTrue("unset: a shipped feature stays on");
    flags[HossFeatures.Christmas].Should().BeTrue("unset: a shipped feature stays on");
    flags[HossFeatures.LearnMode].Should().BeFalse("unset: a new feature stays off");
  }

  [Fact]
  public void Give_the_web_page_the_same_flags()
  {
    var flags = Host.Services.GetRequiredService<FeatureFlags>();

    flags.IsOn(HossFeatures.Music).Should().BeFalse();
    flags.IsOn(HossFeatures.HardBot).Should().BeTrue();
    flags.IsOn(HossFeatures.ThemeSounds).Should().BeTrue();
  }
}
