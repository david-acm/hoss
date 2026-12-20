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

    theme.Christmas!.CardBack.Should().Contain("url(\"data:image/svg+xml,", "an inline flake, no file and no other host")
      .And.EndWith(theme.Palette.CardBack, "over the theme's own back");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheChristianTouchesVisibleWhereTheySit(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);
    var (p, x) = (theme.Palette, theme.Christmas!);

    Contrast(x.Carving, p.BannerBase).Should().BeGreaterThanOrEqualTo(3, $"the nativity's line on the hand result in {name}");
    Contrast(x.Star, p.Background).Should().BeGreaterThanOrEqualTo(3, $"the cross over the win, on the page, in {name}");
    Contrast(x.Star, p.Background).Should().BeGreaterThanOrEqualTo(3, $"the landing page's cross, on the page, in {name}");
    Contrast(x.Star, p.TableBase).Should().BeGreaterThanOrEqualTo(3, $"the cross in the felt's corner, on the felt, in {name}");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheWiseMenFaintBehindThePage(string name)
  {
    var x = HossThemes.All.Single(t => t.Name == name).Christmas!;

    double.Parse(x.FadedOpacity, System.Globalization.CultureInfo.InvariantCulture)
      .Should().BeInRange(.05, .25, "a faded silhouette, very low contrast, never competing with the page");
  }

  [Fact]
  public void KeepWoodsMerryChristmasRibbonReadable()
  {
    var x = HossThemes.Wood.Christmas!;

    Contrast(x.SnowCap, x.Berry).Should().BeGreaterThanOrEqualTo(4.5, "snow-white letters on the red ribbon");
  }

  [Fact]
  public void KeepNeonsMerryChristmasSignReadable()
  {
    var (p, x) = (HossThemes.Neon.Palette, HossThemes.Neon.Christmas!);

    Contrast(x.Berry, p.Background).Should().BeGreaterThanOrEqualTo(4.5, "the lit sign on the page");
    Contrast(x.Holly, p.Background).Should().BeGreaterThanOrEqualTo(3, "the green tubes round it");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void GiveTheSnowVolume(string name)
  {
    var x = HossThemes.All.Single(t => t.Name == name).Christmas!;

    System.Text.RegularExpressions.Regex.Matches(x.SnowVolume, @"drop-shadow\(").Count
      .Should().Be(2, $"a couple of soft shadows give the flakes body in {name}");
    Luminance(x.SnowShine).Should().BeGreaterThanOrEqualTo(Luminance(x.Snow), $"the highlight is the lightest part of a flake in {name}");
    Luminance(x.SnowShine).Should().BeGreaterThanOrEqualTo(Luminance(x.SnowCap), $"and of the snow on a button in {name}");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void GiveTheSnowOnTheButtonsAShadedUndersideAndACastShadow(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);
    var css = theme.SeasonCss(Season.Christmas);
    string Token(string variable) =>
      System.Text.RegularExpressions.Regex.Match(css, $@"--hoss-xmas-{variable}: ([^;]+);") is { Success: true } m ? m.Groups[1].Value : "";

    Token("snow-cast").Should().Contain("drop-shadow(", $"the drift casts a shadow (or a glow) onto the button in {name}");
    Token("snow-deep").Should().MatchRegex("^#[0-9A-F]{6}$", $"the crease under the drift's lip in {name}");
    Luminance(Token("snow-deep")).Should().BeLessThan(Luminance(theme.Christmas!.SnowShade), $"the lip's crease is the darkest part of the snow in {name}");
  }
}
