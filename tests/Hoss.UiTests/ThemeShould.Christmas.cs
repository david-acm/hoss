using Hoss.Ui.Theme;

namespace Hoss.UiTests;

/// <summary>The Christmas layer's colours, checked like the theme's own (a graphic needs 3:1 on what it sits on).</summary>
public sealed partial class ThemeShould
{
  [Theory]
  [MemberData(nameof(Themes))]
  public void GiveEveryThemeAChristmasLayer(string name) =>
    HossThemes.All.Single(t => t.Name == name).Christmas.Should().NotBeNull();

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheSnowVisibleOnThePage(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);
    var (p, x) = (theme.Palette, theme.Christmas!);

    Contrast(x.Snow, p.Background).Should().BeGreaterThanOrEqualTo(3, $"falling snow on the page in {name}");
    Contrast(x.SnowCap, p.Background).Should().BeGreaterThanOrEqualTo(3, $"the snow on the logo against the page in {name}");
  }

  [Fact]
  public void KeepWoodsHollyVisibleOnTheSnowAndTheBanner()
  {
    var (p, x) = (HossThemes.Wood.Palette, HossThemes.Wood.Christmas!);

    x.Style.Should().Be(SeasonStyle.Folk);
    Contrast(x.Holly, x.SnowCap).Should().BeGreaterThanOrEqualTo(3, "holly leaves on the logo's snow");
    Contrast(x.Holly, p.BannerBase).Should().BeGreaterThanOrEqualTo(3, "holly on the hand result's banner");
    Contrast(x.Berry, p.BannerBase).Should().BeGreaterThanOrEqualTo(3, "berries on the hand result's banner");
  }

  [Fact]
  public void KeepNeonsLightsAndStarGlowingOnTheirGround()
  {
    var (p, x) = (HossThemes.Neon.Palette, HossThemes.Neon.Christmas!);

    x.Style.Should().Be(SeasonStyle.Arcade);
    Contrast(x.Star, p.BannerBase).Should().BeGreaterThanOrEqualTo(3, "the star on the hand result's banner");
    foreach (var bulb in new[] { x.Bulb1, x.Bulb2, x.Bulb3, x.Bulb4 })
    {
      Contrast(bulb, p.LogoField).Should().BeGreaterThanOrEqualTo(3, $"the bulb {bulb} on the plaque");
      Contrast(bulb, p.Background).Should().BeGreaterThanOrEqualTo(3, $"the bulb {bulb} on the page");
    }
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheCardBacksStripesUnderTheSnow(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);

    theme.Christmas!.CardBack.Should().StartWith("url(\"data:image/svg+xml,", "an inline flake, no file and no other host")
      .And.EndWith(theme.Palette.CardBack, "over the theme's own back");
  }
}
