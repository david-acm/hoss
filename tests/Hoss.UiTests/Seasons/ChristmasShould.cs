using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Seasons;

/// <summary>
/// The Christmas layer: on in December (the harness's clock), off in July, forced either way by the calendar's hook; laid
/// over each theme as tokens, and a few small decorations only while it is on.
/// </summary>
public sealed class ChristmasShould : UiTest
{
  private static readonly SeasonLook Folk = new(Season.Christmas, SeasonStyle.Folk);
  private static readonly SeasonLook Arcade = new(Season.Christmas, SeasonStyle.Arcade);

  private void OnDate(int month, int day, Season? forced = null) =>
    Services.AddSingleton(new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, month, day, 12, 0, 0, TimeSpan.Zero))) { Forced = forced });

  private IRenderedComponent<HossThemeProvider> LogoInTheProvider() =>
    Render<HossThemeProvider>(p => p.AddChildContent<Logo>());

  [Fact]
  public void DressTheWoodenLogoWithSnowAndHollyInDecember()
  {
    var cut = LogoInTheProvider();

    var season = cut.Find("[data-testid=logo-season]");
    season.GetAttribute("data-season").Should().Be("christmas");
    season.GetAttribute("data-style").Should().Be("folk");
    season.QuerySelector("path.snow").Should().NotBeNull("snow rests on the marker's keystone top");
    season.QuerySelectorAll(".holly .berry").Should().HaveCount(3);
  }

  [Fact]
  public void HangAStringOfLightsOnTheNeonLogo()
  {
    Services.GetRequiredService<ThemeService>().Select("neon");

    var cut = LogoInTheProvider();

    var season = cut.Find("[data-testid=logo-season]");
    season.GetAttribute("data-style").Should().Be("arcade");
    season.QuerySelector("path.wire").Should().NotBeNull();
    season.QuerySelectorAll("ellipse.bulb").Should().HaveCount(10);
  }

  [Fact]
  public void KeepTheLogoAsItIsInJuly()
  {
    OnDate(7, 14);

    var cut = LogoInTheProvider();

    cut.FindAll("[data-testid=logo-season]").Should().BeEmpty();
    cut.FindAll("style#hoss-season").Should().BeEmpty();
  }

  [Fact]
  public void KeepTheSeasonOffWhenForcedOffInDecember()
  {
    OnDate(12, 14, forced: Season.None);

    LogoInTheProvider().FindAll("[data-testid=logo-season]").Should().BeEmpty();
  }

  [Fact]
  public void DressUpWhenForcedOnInJuly()
  {
    OnDate(7, 14, forced: Season.Christmas);

    LogoInTheProvider().FindAll("[data-testid=logo-season]").Should().HaveCount(1);
  }

  [Fact]
  public void LayTheSeasonsTokensOverTheTheme()
  {
    var cut = LogoInTheProvider();

    var css = cut.Find("style#hoss-season");
    css.GetAttribute("data-season").Should().Be("christmas");
    css.TextContent.Should().Contain($"--hoss-xmas-snow: {HossThemes.Wood.Christmas!.Snow};")
      .And.Contain("--hoss-card-back: var(--hoss-xmas-card-back);", "the face-down cards are flecked with snow");
  }

  [Fact]
  public void EmitACssVariableForEverySeasonToken()
  {
    foreach (var theme in HossThemes.All)
    {
      var css = theme.SeasonCss(Season.Christmas);
      foreach (var token in typeof(ChristmasPalette).GetProperties().Where(p => p.PropertyType == typeof(string)))
      {
        var variable = "--hoss-xmas-" + System.Text.RegularExpressions.Regex.Replace(token.Name, "(?<!^)([A-Z])", "-$1").ToLowerInvariant();
        css.Should().Contain($"{variable}: {token.GetValue(theme.Christmas)};", $"{theme.Name} sets {token.Name}");
      }

      theme.SeasonCss(Season.None).Should().BeEmpty($"{theme.Name} adds nothing out of season");
    }
  }

  [Fact]
  public void DressEachThemeInItsOwnIdiom()
  {
    HossThemes.Wood.LookFor(Season.Christmas).Should().Be(Folk);
    HossThemes.Neon.LookFor(Season.Christmas).Should().Be(Arcade);
    HossThemes.Wood.LookFor(Season.None).Should().BeNull();
  }

  [Fact]
  public void LetSnowFallBehindTheLandingPageInSeason()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var snow = cut.Find("[data-testid=snowfall]");
    snow.GetAttribute("aria-hidden").Should().Be("true");
    snow.QuerySelectorAll(":scope > .layer svg.flake").Count.Should().BeInRange(16, 32, "a snowfall in three depths; the blizzard's flakes wait unseen");
  }

  [Fact]
  public void LeaveTheLandingPageClearOutOfSeason() =>
    Render<Home>().FindAll("[data-testid=snowfall]").Should().BeEmpty();

  [Fact]
  public void LetSnowFallBehindTheLobbyInSeason()
  {
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code).AddCascadingValue(Arcade));

    cut.Find("[data-testid=snowfall]").GetAttribute("data-style").Should().Be("arcade");
  }

  [Theory]
  [InlineData("folk", "holly")]
  [InlineData("arcade", "star")]
  public void PinASeasonalOrnamentInTheFeltsCorner(string style, string ornament)
  {
    var cut = OpenGame(Dealt(GameStage.Bidding), style == "folk" ? Folk : Arcade);

    cut.Find("[data-testid=table] [data-testid=felt-season]").ClassList.Should().Contain(ornament);
    cut.FindAll("[data-testid=snowfall]").Should().BeEmpty("no snow at the table: it would show through the dimmed cards");
  }

  [Fact]
  public void LeaveTheFeltPlainOutOfSeason() =>
    OpenGame(Dealt(GameStage.Bidding), look: null).FindAll("[data-testid=felt-season]").Should().BeEmpty();

  [Theory]
  [InlineData("folk", "holly")]
  [InlineData("arcade", "star")]
  public void TuckASeasonalOrnamentInTheHandSummary(string style, string ornament)
  {
    var cut = OpenGame(Scored(), style == "folk" ? Folk : Arcade);

    var sprig = cut.Find("[data-testid=hand-summary] [data-testid=summary-season]");
    sprig.ClassList.Should().Contain(ornament);
    sprig.GetAttribute("aria-hidden").Should().Be("true");
  }

  [Fact]
  public void LeaveTheHandSummaryPlainOutOfSeason() =>
    OpenGame(Scored(), look: null).FindAll("[data-testid=summary-season]").Should().BeEmpty();

  [Fact]
  public void FlankTheWinnersCrownWithSnowflakes()
  {
    var cut = OpenGame(Won(), Folk);

    cut.Find("[data-testid=game-won] svg.crown [data-testid=won-season]").QuerySelectorAll(".flake").Should().HaveCount(2);
  }

  [Fact]
  public void LeaveTheCrownPlainOutOfSeason() =>
    OpenGame(Won(), look: null).FindAll("[data-testid=won-season]").Should().BeEmpty();

  private IRenderedComponent<Game> OpenGame(GameResponse game, SeasonLook? look)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = look is null
      ? Render<Game>(p => p.Add(g => g.GameId, Code))
      : Render<Game>(p => p.Add(g => g.GameId, Code).AddCascadingValue(look));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }
}
