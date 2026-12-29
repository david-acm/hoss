using System.Globalization;
using System.Text.RegularExpressions;
using Hoss.Ui.Layout;
using Hoss.Ui.Theme;
using Microsoft.JSInterop;
using Microsoft.Extensions.DependencyInjection;
using Hoss.UiTests.Harness;
using MudBlazor.Utilities;

namespace Hoss.UiTests;

public sealed partial class ThemeShould : UiTest
{
  private static readonly HossTheme Other = HossThemes.Default with { Name = "other" };

  private const double Text = 4.5;   // WCAG 1.4.3 normal text

  public static TheoryData<string> Themes() => [.. HossThemes.All.Select(t => t.Name)];

  [Fact]
  public void ShipTheWoodenTableFirstAndNeonSecond()
  {
    HossThemes.All.Select(t => t.Name).Should().Equal("wood", "neon");
    HossThemes.Default.Should().BeSameAs(HossThemes.Wood);
    HossThemes.Wood.Title.Should().Be("Wooden table");
    HossThemes.Neon.Title.Should().Be("Neon");
  }

  [Fact]
  public void GiveEachThemeItsOwnFaces()
  {
    HossThemes.Wood.Palette.FontDisplay.Should().StartWith("'Alfa Slab One'");
    HossThemes.Wood.Palette.Font.Should().StartWith("'Zilla Slab'");
    HossThemes.Neon.Palette.FontDisplay.Should().StartWith("'Press Start 2P'");
    HossThemes.Neon.Palette.FontLabel.Should().StartWith("VT323");
    HossThemes.Neon.Palette.Font.Should().StartWith("Inter");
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
    string.Join(", ", theme.MudTheme.Typography.Default.FontFamily!).Should().Be(theme.Palette.Font.Replace("'", ""), "MudBlazor adds the quotes");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTextOnFilledButtonsReadable(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.PrimaryContrast, p.Primary).Should().BeGreaterThanOrEqualTo(Text, "text on filled primary buttons");
    Contrast(p.SecondaryContrast, p.Secondary).Should().BeGreaterThanOrEqualTo(Text, "text on filled secondary buttons");
    Contrast(p.Text, p.Raised).Should().BeGreaterThanOrEqualTo(Text, "text on quiet buttons");
  }

  /// <summary>Every colour that carries text, a team or a state, on every ground it is drawn on (AA, 4.5:1).</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepEveryForegroundReadableOnEveryGround(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;
    var grounds = new Dictionary<string, string> { ["page"] = p.Background, ["surface"] = p.Surface, ["table"] = p.TableBase };
    var foregrounds = new Dictionary<string, string>
    {
      ["text"] = p.Text, ["muted text"] = p.TextMuted, ["primary"] = p.Primary, ["error"] = p.Error,
      ["team us"] = p.TeamUs, ["team them"] = p.TeamThem,
    };

    foreach (var (ground, back) in grounds)
      foreach (var (fore, colour) in foregrounds)
        Contrast(colour, back).Should().BeGreaterThanOrEqualTo(Text, $"{fore} on the {ground} in {name}");
  }

  /// <summary>The team strips along the felt's edges: a graphic, so 3:1 on the felt; and each strip reads as its team's own.</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void EdgeTheFeltInTeamColoursThatStandOutFromIt(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.FeltEdgeUs, p.TableBase).Should().BeGreaterThanOrEqualTo(3, $"your team's edge on the felt in {name}");
    Contrast(p.FeltEdgeThem, p.TableBase).Should().BeGreaterThanOrEqualTo(3, $"their team's edge on the felt in {name}");
    p.FeltEdgeUs.Should().NotBe(p.FeltEdgeThem);
  }

  /// <summary>
  /// Neon's team strips are quiet (owner decision): dimmer than the team colours themselves, and no brighter than
  /// 4.5:1 on the felt, yet still a clear cyan and a clear pink, far apart in hue.
  /// </summary>
  [Fact]
  public void KeepNeonsFeltEdgesQuietButTellTheTeamsApart()
  {
    var p = HossThemes.Neon.Palette;

    Contrast(p.FeltEdgeUs, p.TableBase).Should().BeLessThan(Contrast(p.TeamUs, p.TableBase), "your edge is dimmer than your team colour");
    Contrast(p.FeltEdgeThem, p.TableBase).Should().BeLessThan(Contrast(p.TeamThem, p.TableBase), "their edge is dimmer than their team colour");
    Contrast(p.FeltEdgeUs, p.TableBase).Should().BeLessThanOrEqualTo(Text, "your edge stays understated on the felt");
    Contrast(p.FeltEdgeThem, p.TableBase).Should().BeLessThanOrEqualTo(Text, "their edge stays understated on the felt");
    Hue(p.FeltEdgeUs).Should().BeInRange(170, 200, "your edge is still cyan");
    Hue(p.FeltEdgeThem).Should().BeInRange(300, 340, "their edge is still pink");
  }

  /// <summary>The WINNING / WON tag on the trick's best card is filled with its team's colour.</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheWinningTagReadableInBothTeamColours(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.Background, p.TeamUs).Should().BeGreaterThanOrEqualTo(Text, "the tag on our winning card");
    Contrast(p.Background, p.TeamThem).Should().BeGreaterThanOrEqualTo(Text, "the tag on their winning card");
  }

  /// <summary>A bid card: its "BID" caption on the card face and a pass on its dull face (the HIGH BID tag shares the WINNING tag's colours).</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheBidCardsReadable(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.CardInkMuted, p.CardFace).Should().BeGreaterThanOrEqualTo(Text, $"the BID caption in {name}");
    Contrast(p.SuitBlack, p.CardPassed).Should().BeGreaterThanOrEqualTo(Text, $"PASS on a passed bid in {name}");
  }

  /// <summary>The hand result: its headline, points and line on the banner, and the change chips on the score panel.</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheHandResultReadable(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.Made, p.BannerBase).Should().BeGreaterThanOrEqualTo(Text, "a made hand on the banner");
    Contrast(p.Set, p.BannerBase).Should().BeGreaterThanOrEqualTo(Text, "a set hand on the banner");
    Contrast(p.BannerText, p.BannerBase).Should().BeGreaterThanOrEqualTo(Text, "the bid line on the banner");
    Contrast(p.BannerMuted, p.BannerBase).Should().BeGreaterThanOrEqualTo(Text, "the hand number on the banner");
    Contrast(p.Background, p.Success).Should().BeGreaterThanOrEqualTo(Text, "a gained-points chip");
    Contrast(p.Background, p.Error).Should().BeGreaterThanOrEqualTo(Text, "a lost-points chip");
    Contrast(p.Sparkle, p.Background).Should().BeGreaterThanOrEqualTo(3, "the sparkles (a graphic, 3:1)");
  }

  /// <summary>
  /// The logo's lettering on its field, every stop of its brass gradient included, and the plaque against the page it
  /// hangs on, every stop of the rim's sheen included.
  /// </summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheLogoReadable(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    foreach (var (stop, colour) in LetterStops(p))
      Contrast(colour, p.LogoField).Should().BeGreaterThanOrEqualTo(Text, $"HOSS at its {stop} stop on the plaque in {name}");
    Contrast(p.BrassInk, p.LogoField).Should().BeGreaterThanOrEqualTo(Text, $"the line under HOSS on the plaque in {name}");
    foreach (var (stop, colour) in new[] { ("highlight", p.LogoRimHi), ("base", p.LogoRim), ("shade", p.LogoRimLo) })
      Contrast(colour, p.Background).Should().BeGreaterThanOrEqualTo(3, $"the plaque's rim at its {stop} on the page in {name} (a graphic, 3:1)");
  }

  /// <summary>The text on a brass-faced button (PLAY, CONTINUE, PLAY AGAIN, the landing tiles) on every stop of the face.</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTextOnBrassReadable(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    var stops = Colours(p.BrassFace);
    stops.Should().NotBeEmpty($"the brass face in {name} is drawn in colours");
    foreach (var stop in stops)
      Contrast(p.PrimaryContrast, stop).Should().BeGreaterThanOrEqualTo(Text, $"button text on the brass face at {stop} in {name}");
  }

  /// <summary>The game-won crown in brass on the page, and the felt's brass frame between the page and the felt (graphics, 3:1).</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheBrassGraphicsVisible(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    foreach (var (stop, colour) in LetterStops(p))
      Contrast(colour, p.Background).Should().BeGreaterThanOrEqualTo(3, $"the game-won crown at its {stop} stop in {name}");
    foreach (var stop in Colours(p.TableFrame))
      Contrast(stop, p.Background).Should().BeGreaterThanOrEqualTo(3, $"the felt's frame at {stop} on the page in {name}");
  }

  /// <summary>
  /// The turn ring is the brightest, most saturated brass on the table, whatever brass sits around it, and stands out
  /// on the felt; the seat whose turn it is takes its border in the same colour.
  /// </summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepTheTurnRingTheBrightestBrass(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    p.Ring.Should().Contain(p.RingColour, "the ring is drawn in its colour");
    p.RingLive.Should().Contain(p.RingColour, "the live button's ring is the same ring");
    Luminance(p.RingColour).Should().BeGreaterThanOrEqualTo(Luminance(p.Brass), $"the ring is no darker than the brass in {name}");
    Saturation(p.RingColour).Should().BeGreaterThanOrEqualTo(Saturation(p.Brass), $"the ring is no duller than the brass in {name}");
    Contrast(p.RingColour, p.TableBase).Should().BeGreaterThanOrEqualTo(3, $"the ring on the felt in {name}");
  }

  /// <summary>On wood a live main button's ring stands 2px off its brass face, across a gap in the surface colour (owner decision).</summary>
  [Fact]
  public void RingTheLiveButtonAcrossADarkGapOnWood()
  {
    var p = HossThemes.Wood.Palette;

    p.RingLive.Should().StartWith($"0 0 0 2px {p.Surface}, 0 0 0 5px {p.RingColour}");
  }

  /// <summary>Wood's brass is polished metal: a highlight lighter than its base, a shade darker, a face and a frame that vary.</summary>
  [Fact]
  public void PolishTheBrassOnWood()
  {
    var p = HossThemes.Wood.Palette;

    Luminance(p.BrassHi).Should().BeGreaterThan(Luminance(p.Brass));
    Luminance(p.BrassLo).Should().BeLessThan(Luminance(p.Brass));
    Luminance(p.LogoRimHi).Should().BeGreaterThan(Luminance(p.LogoRim));
    Luminance(p.LogoRimLo).Should().BeLessThan(Luminance(p.LogoRim));
    Colours(p.BrassFace).Distinct().Should().HaveCountGreaterThan(2, "the face is a gradient with a step");
    Colours(p.TableFrame).Distinct().Should().HaveCountGreaterThan(2, "the frame is a sheen");
    p.BrassOutline.Should().MatchRegex("^#[0-9A-F]{6}$");
  }

  /// <summary>Neon is left exactly as it was (owner decision): every brass token is its flat yellow, no outline, frame or bevel.</summary>
  [Fact]
  public void LeaveNeonFlat()
  {
    var p = HossThemes.Neon.Palette;

    new[] { p.Brass, p.BrassHi, p.BrassLight, p.BrassShade, p.BrassLo, p.BrassInk, p.BrassEdge, p.BrassFace, p.RingColour }
      .Should().AllBe(p.Primary);
    new[] { p.LogoRimHi, p.LogoRimLo }.Should().AllBe(p.LogoRim);
    p.BrassOutline.Should().Be("none");
    p.TableFrame.Should().Be("none");
    p.BrassBevel.Should().Be("0 0 #0000", "an empty shadow, so it can lead a box-shadow list");
    p.RingLive.Should().Be(p.Ring);
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void KeepSuitsAndRanksReadableOnTheCardFace(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Contrast(p.SuitBlack, p.CardFace).Should().BeGreaterThanOrEqualTo(Text, "black ranks");
    Contrast(p.SuitRed, p.CardFace).Should().BeGreaterThanOrEqualTo(Text, "red ranks");
    Contrast(p.SuitRedText, p.Surface).Should().BeGreaterThanOrEqualTo(Text, "a red suit's name in the first game's words");
    Contrast(p.PrimaryContrast, p.Primary).Should().BeGreaterThanOrEqualTo(Text, "the R/L bar badge");
  }

  /// <summary>
  /// The trump watermark (design option C): visible on the felt for a red and a black suit, but quiet, so a card, the
  /// WINNING crown and the turn ring always win (between about 1.15:1 and 1.6:1 against the felt).
  /// </summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void PressTheTrumpIntoTheFeltVisiblyButQuietly(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    foreach (var (suit, ink) in new[] { ("red", p.TrumpMarkRed), ("black", p.TrumpMarkBlack) })
    {
      var mark = Contrast(Over(ink, p.TableBase), p.TableBase);
      mark.Should().BeInRange(1.15, 1.6, $"a {suit} trump on the felt in {name}");
      mark.Should().BeLessThan(Contrast(p.Primary, p.TableBase), $"the {suit} trump stays below the crown and the ring in {name}");
      mark.Should().BeLessThan(Contrast(p.CardFace, p.TableBase), $"the {suit} trump stays below the cards in {name}");
    }
  }

  /// <summary>The band on a trump card is a graphic: its edge stands out from the card face at 3:1 (WCAG 1.4.11).</summary>
  [Theory]
  [MemberData(nameof(Themes))]
  public void BandTrumpCardsVisiblyOnTheCardFace(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;

    Math.Max(Contrast(p.TrumpBand, p.CardFace), Contrast(p.TrumpBandEdge, p.CardFace))
      .Should().BeGreaterThanOrEqualTo(3, $"the trump band on a card in {name}");
    Contrast(p.TrumpBandEdge, p.CardFace).Should().BeGreaterThanOrEqualTo(3, $"the band's edge on the card face in {name}");
  }

  [Theory]
  [MemberData(nameof(Themes))]
  public void LoadEveryFaceItUsesFromThisLibrary(string name)
  {
    var p = HossThemes.All.Single(t => t.Name == name).Palette;
    var families = new[] { p.Font, p.FontDisplay, p.FontLabel, p.FontRank }.Select(f => f.Split(',')[0].Trim(' ', '\''));

    foreach (var family in families)
      HossFonts.Faces.Should().Contain(f => f.Family == family, $"{name} uses {family}");
  }

  [Fact]
  public void SelfHostEveryFace()
  {
    var wwwroot = Path.Join(RepositoryRoot(), "src", "Hoss.Ui", "wwwroot");

    foreach (var face in HossFonts.Faces)
      File.Exists(Path.Join(wwwroot, "fonts", face.File)).Should().BeTrue($"{face.File} is served from _content/Hoss.Ui/fonts");
    HossFonts.Css.Should().Contain("src: url('_content/Hoss.Ui/fonts/alfa-slab-one-latin-400-normal.woff2') format('woff2')");
    HossFonts.Css.Should().NotContain("googleapis", "fonts are self-hosted (no third-party request)");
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

  [Fact]
  public void PutTheFontFacesOnThePage()
  {
    var cut = Render<HossThemeProvider>();

    cut.Find("style#hoss-fonts").TextContent.Should().Contain("@font-face").And.Contain("'Zilla Slab'");
  }

  [Fact]
  public void RememberTheChosenThemeInThisBrowser()
  {
    var themes = Services.GetRequiredService<ThemeService>();
    var cut = Render<HossThemeProvider>();

    cut.InvokeAsync(() => themes.Select("neon"));

    cut.WaitForAssertion(() =>
      JSInterop.VerifyInvoke("localStorage.setItem").Arguments.Should().Equal("hoss-theme", "neon"));
  }

  [Fact]
  public void RestoreTheThemeThisBrowserChoseBefore()
  {
    JSInterop.Setup<string?>("localStorage.getItem", "hoss-theme").SetResult("neon");
    var themes = Services.GetRequiredService<ThemeService>();

    var cut = Render<HossThemeProvider>();

    cut.WaitForAssertion(() => themes.Current.Should().BeSameAs(HossThemes.Neon));
  }

  [Fact]
  public void IgnoreAStoredThemeItNoLongerHas()
  {
    JSInterop.Setup<string?>("localStorage.getItem", "hoss-theme").SetResult("disco");
    var themes = Services.GetRequiredService<ThemeService>();

    Render<HossThemeProvider>();

    themes.Current.Should().BeSameAs(HossThemes.Default);
  }

  /// <summary>
  /// The neon flash: the stored theme was read after the first render, so a neon player saw the wooden
  /// table first. Nothing of the theme is painted until the stored choice is known.
  /// </summary>
  [Fact]
  public void PaintNoThemeUntilTheStoredOneIsKnown()
  {
    var stored = JSInterop.Setup<string?>("localStorage.getItem", "hoss-theme");

    var cut = Render<HossThemeProvider>();

    cut.FindAll("style#hoss-theme").Should().BeEmpty("the default theme must not paint before the stored one is read");

    stored.SetResult("neon");

    cut.WaitForAssertion(() => cut.Find("style#hoss-theme").TextContent.Should().Contain($"--hoss-primary: {HossThemes.Neon.Palette.Primary};"));
  }

  [Fact]
  public void HoldThePageUntilTheThemeIsKnown()
  {
    var stored = JSInterop.Setup<string?>("localStorage.getItem", "hoss-theme");

    var cut = Render<MainLayout>(p => p.Add(l => l.Body, b => b.AddMarkupContent(0, "<p id=\"page\">table</p>")));

    cut.FindAll("#page").Should().BeEmpty("the page waits for its theme");

    stored.SetResult("neon");

    cut.WaitForAssertion(() => cut.Find("#page").TextContent.Should().Be("table"));
    cut.Find("style#hoss-theme").TextContent.Should().Contain($"--hoss-primary: {HossThemes.Neon.Palette.Primary};");
  }

  [Fact]
  public void FallBackToTheDefaultWhenStorageFails()
  {
    JSInterop.Setup<string?>("localStorage.getItem", "hoss-theme").SetException(new JSException("no storage"));

    var cut = Render<HossThemeProvider>();

    cut.WaitForAssertion(() => cut.Find("style#hoss-theme").TextContent.Should().Contain($"--hoss-primary: {HossThemes.Wood.Palette.Primary};"));
  }

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }

  /// <summary>The logo's lettering (and the crown's) from top to foot.</summary>
  private static (string Stop, string Colour)[] LetterStops(HossPalette p) =>
    [("highlight", p.BrassHi), ("light", p.BrassLight), ("base", p.Brass), ("shade", p.BrassShade)];

  /// <summary>Every opaque #RRGGBB colour in a CSS value (a gradient's stops).</summary>
  private static string[] Colours(string css) =>
    [.. Regex.Matches(css, "#[0-9A-Fa-f]{6}(?![0-9A-Fa-f])").Select(m => m.Value)];

  /// <summary>HSL saturation of a #RRGGBB colour (0-1).</summary>
  private static double Saturation(string hex)
  {
    double Channel(int i) => int.Parse(hex.AsSpan(1 + 2 * i, 2), NumberStyles.HexNumber) / 255.0;
    var (r, g, b) = (Channel(0), Channel(1), Channel(2));
    var (max, min) = (Math.Max(r, Math.Max(g, b)), Math.Min(r, Math.Min(g, b)));
    var light = (max + min) / 2;
    return max == min ? 0 : (max - min) / (1 - Math.Abs(2 * light - 1));
  }

  /// <summary>WCAG contrast ratio of two #RRGGBB colours.</summary>
  private static double Contrast(string a, string b)
  {
    var (la, lb) = (Luminance(a), Luminance(b));
    return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
  }

  /// <summary>A #RRGGBBAA colour laid over an opaque #RRGGBB ground, as the eye sees it (#RRGGBB).</summary>
  private static string Over(string ink, string ground)
  {
    int Channel(string hex, int i) => int.Parse(hex.AsSpan(1 + 2 * i, 2), NumberStyles.HexNumber);
    var alpha = ink.Length == 9 ? Channel(ink, 3) / 255.0 : 1;
    return "#" + string.Concat(Enumerable.Range(0, 3).Select(i =>
      ((int)Math.Round(Channel(ink, i) * alpha + Channel(ground, i) * (1 - alpha))).ToString("X2", CultureInfo.InvariantCulture)));
  }

  /// <summary>Hue of a #RRGGBB colour in degrees (0-360).</summary>
  private static double Hue(string hex)
  {
    double Channel(int i) => int.Parse(hex.AsSpan(1 + 2 * i, 2), NumberStyles.HexNumber) / 255.0;
    var (r, g, b) = (Channel(0), Channel(1), Channel(2));
    var (max, min) = (Math.Max(r, Math.Max(g, b)), Math.Min(r, Math.Min(g, b)));
    if (max == min)
      return 0;
    var h = max == r ? (g - b) / (max - min) % 6 : max == g ? (b - r) / (max - min) + 2 : (r - g) / (max - min) + 4;
    return (h * 60 + 360) % 360;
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

  /// <summary>An emoji in a shout is drawn in the system's colour-emoji face (none is self-hosted), sized per theme.</summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public void DrawShoutEmojiInTheSystemsColourFace(string name)
  {
    var css = HossThemes.All.Single(t => t.Name == name).CssVariables;

    css.Should().Contain("--hoss-font-emoji: 'Apple Color Emoji', 'Segoe UI Emoji', 'Noto Color Emoji', sans-serif;");
    css.Should().MatchRegex(@"--hoss-reaction-emoji-size: \d+(\.\d+)?em;");
  }
}
