using System.Globalization;
using System.Text.RegularExpressions;
using Hoss.Ui.Theme;
using Microsoft.Extensions.DependencyInjection;
using Hoss.UiTests.Harness;
using MudBlazor.Utilities;

namespace Hoss.UiTests;

public sealed class ThemeShould : UiTest
{
  private static readonly HossTheme Other = HossThemes.Default with { Name = "other" };

  public static TheoryData<string> Themes() => [.. HossThemes.All.Select(t => t.Name)];

  [Fact]
  public void ShipOnePlaceholderThemeNamedDefault()
  {
    HossThemes.All.Should().ContainSingle().Which.Should().BeSameAs(HossThemes.Default);
    HossThemes.Default.Name.Should().Be("default");
  }

  [Fact]
  public void StartOnTheFirstRegisteredTheme()
  {
    new ThemeService(HossThemes.All).Current.Should().BeSameAs(HossThemes.Default);
  }

  [Fact]
  public void SwitchToANamedThemeAndSaySo()
  {
    var themes = new ThemeService([HossThemes.Default, Other]);
    var changed = 0;
    themes.Changed += () => changed++;

    themes.Select("other");

    themes.Current.Should().BeSameAs(Other);
    changed.Should().Be(1);
  }

  [Fact]
  public void RefuseAThemeItDoesNotHave()
  {
    var select = () => new ThemeService(HossThemes.All).Select("nope");

    select.Should().Throw<ArgumentException>();
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void EmitACssVariableForEveryToken(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);

    foreach (var token in typeof(HossPalette).GetProperties().Where(p => p.PropertyType == typeof(string)))
    {
      var variable = "--hoss-" + Regex.Replace(token.Name, "(?<!^)([A-Z])", "-$1").ToLowerInvariant();
      theme.CssVariables.Should().Contain($"{variable}: {token.GetValue(theme.Palette)};");
    }
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void BuildTheMudThemeFromThePalette(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);

    theme.MudTheme.PaletteLight.Primary.Should().Be(new MudColor(theme.Palette.Primary));
    theme.MudTheme.PaletteLight.Background.Should().Be(new MudColor(theme.Palette.Background));
    theme.MudTheme.LayoutProperties.DefaultBorderRadius.Should().Be(theme.Palette.Radius);
    string.Join(", ", theme.MudTheme.Typography.Default.FontFamily!).Should().Be(theme.Palette.Font);
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTextReadable(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.PrimaryContrast, p.Primary).Should().BeGreaterThanOrEqualTo(4.5, "text on filled primary buttons");
    Contrast(p.SecondaryContrast, p.Secondary).Should().BeGreaterThanOrEqualTo(4.5, "text on filled secondary buttons");
    Contrast(p.Text, p.Background).Should().BeGreaterThanOrEqualTo(4.5, "body text");
    Contrast(p.Text, p.Surface).Should().BeGreaterThanOrEqualTo(4.5, "text on cards");
  }

  [Fact]
  public void PutTheCurrentThemeOnThePage()
  {
    var themes = new ThemeService([HossThemes.Default, Other with { Palette = Other.Palette with { Primary = "#123456" } }]);
    Services.AddSingleton(themes);

    var cut = Render<HossThemeProvider>();
    cut.Find("style#hoss-theme").TextContent.Should().Contain($"--hoss-primary: {HossThemes.Default.Palette.Primary};");

    cut.InvokeAsync(() => themes.Select("other"));

    cut.WaitForAssertion(() => cut.Find("style#hoss-theme").TextContent.Should().Contain("--hoss-primary: #123456;"));
  }

  /// <summary>WCAG contrast ratio of two #RRGGBB colours.</summary>
  private static double Contrast(string a, string b)
  {
    var (la, lb) = (Luminance(a), Luminance(b));
    return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
  }

  private static double Luminance(string hex)
  {
    double Channel(int i)
    {
      var c = int.Parse(hex.AsSpan(1 + 2 * i, 2), NumberStyles.HexNumber) / 255.0;
      return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }

    return 0.2126 * Channel(0) + 0.7152 * Channel(1) + 0.0722 * Channel(2);
  }
}
