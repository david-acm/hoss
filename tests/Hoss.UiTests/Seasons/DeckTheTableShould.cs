using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Seasons;

/// <summary>
/// "Deck the Table" (the owner's Christmas direction): a garland along the felt's top edge, snow falling inside the
/// felt, Santa hats on the seat badges, a sparkle round the card that took a trick, a MERRY CHRISTMAS ribbon with a small
/// cross over the win, the nativity on the hand result and the three wise men behind the landing page. Each is drawn
/// only with the season's look cascaded, which the provider gives only in season and with the Christmas flag on.
/// </summary>
public sealed class DeckTheTableShould : UiTest
{
  private static readonly SeasonLook Folk = new(Season.Christmas, SeasonStyle.Folk);
  private static readonly SeasonLook Arcade = new(Season.Christmas, SeasonStyle.Arcade);

  public static TheoryData<string> Styles => ["folk", "arcade"];

  private static SeasonLook Look(string style) => style == "folk" ? Folk : Arcade;

  // ---- The garland ----

  [Theory]
  [MemberData(nameof(Styles))]
  public void HangAGarlandWithLightsAlongTheFeltsTopEdge(string style)
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), Look(style));

    var garland = cut.Find("[data-testid=table] > [data-testid=felt-garland]");
    garland.GetAttribute("data-style").Should().Be(style);
    garland.GetAttribute("aria-hidden").Should().Be("true");
    garland.QuerySelectorAll("svg.bulb").Should().HaveCount(Garland.Swags * 3, "three lights on every swag");
    garland.QuerySelectorAll(".berry").Should().HaveCount(style == "folk" ? Garland.Swags + 1 : 0, "berries on the wooden garland only");
  }

  [Fact]
  public void HangTheGarlandBehindTheCards()
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), Folk);

    var felt = cut.Find("[data-testid=table]").Children.Select(c => c.GetAttribute("data-testid") ?? c.ClassName).ToList();
    felt.IndexOf("felt-garland").Should().BeLessThan(felt.IndexOf("trick-area"), "the cards and their tags paint over it");
  }

  [Fact]
  public void LeaveTheFeltBareOutOfSeason()
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), look: null);

    cut.FindAll("[data-testid=felt-garland]").Should().BeEmpty();
    cut.FindAll("[data-testid=felt-snow]").Should().BeEmpty();
    cut.FindAll("[data-testid=santa-hat]").Should().BeEmpty();
  }

  // ---- Snow inside the felt ----

  [Theory]
  [MemberData(nameof(Styles))]
  public void LetALightSnowFallInsideTheFeltBehindEverything(string style)
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), Look(style));

    var snow = cut.Find("[data-testid=table] > [data-testid=felt-snow]");
    snow.GetAttribute("aria-hidden").Should().Be("true");
    snow.QuerySelectorAll("svg.flake").Should().HaveCount(9, "about nine flakes on a phone: light, not a blizzard");
    cut.Find("[data-testid=table]").FirstElementChild!.GetAttribute("data-testid")
      .Should().Be("felt-snow", "first in the felt: the trump mark, the cards and every label paint over it");
  }

  [Fact]
  public void KeepTheFeltSnowLight()
  {
    foreach (var theme in HossThemes.All)
      double.Parse(theme.Christmas!.SnowOpacity, System.Globalization.CultureInfo.InvariantCulture)
        .Should().BeLessThanOrEqualTo(.7, $"{theme.Name}'s snow stays in the background");
  }

  // ---- Santa hats ----

  [Theory]
  [MemberData(nameof(Styles))]
  public void PutASantaHatOnEverySeatBadge(string style)
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), Look(style));

    var hats = cut.FindAll("[data-testid^=seat-badge-] > [data-testid=santa-hat]");
    hats.Should().HaveCount(3, "the three seats round the felt");
    hats.Should().OnlyContain(h => h.GetAttribute("aria-hidden") == "true" && h.GetAttribute("data-style") == style);
  }

  [Fact]
  public void KeepTheBadgesNameAsItIsUnderTheHat()
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), Folk);

    cut.Find("[data-testid=seat-badge-1]").GetAttribute("aria-label").Should().NotContain("hat");
    cut.Find("[data-testid=seat-badge-1] .name").TextContent.Should().Be("Ben");
  }

  // ---- A sparkle when a trick is won ----

  [Fact]
  public async Task SparkleRoundTheCardThatTookTheTrick()
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), Folk);

    await PushAsync(cut, DeeTookTheTrick());

    var collect = cut.WaitForElement("[data-testid=trick-collect]");
    var sparkle = collect.QuerySelector(".won [data-testid=trick-sparkle]");
    sparkle.Should().NotBeNull("the A♠ took it");
    sparkle!.ParentElement!.QuerySelector("[data-testid=card-AS]").Should().NotBeNull();
    collect.QuerySelectorAll("[data-testid=trick-sparkle]").Should().ContainSingle("only round the winning card");
  }

  [Fact]
  public async Task TakeATrickWithoutASparkleOutOfSeason()
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), look: null);

    await PushAsync(cut, DeeTookTheTrick());

    cut.WaitForElement("[data-testid=trick-collect]");
    cut.FindAll("[data-testid=trick-sparkle]").Should().BeEmpty();
  }

  // ---- The win: a MERRY CHRISTMAS ribbon and a small cross ----

  [Theory]
  [MemberData(nameof(Styles))]
  public void GreetTheWinWithAMerryChristmasRibbonUnderASmallCross(string style)
  {
    var cut = OpenGame(Won(), Look(style));

    var ribbon = cut.Find("[data-testid=game-won] [data-testid=won-ribbon]");
    ribbon.GetAttribute("data-style").Should().Be(style);
    ribbon.TextContent.Trim().Should().Be("MERRY CHRISTMAS");
    var cross = ribbon.QuerySelector("[data-testid=won-cross]")!;
    cross.GetAttribute("aria-hidden").Should().Be("true");
    cross.QuerySelector("path")!.GetAttribute("d").Should().Be(SeasonArt.Cross);
    ribbon.NextElementSibling!.GetAttribute("data-testid").Should().Be("won-over", "above GAME OVER, clear of the score");
  }

  [Fact]
  public void LeaveTheWinPlainOutOfSeason()
  {
    var cut = OpenGame(Won(), look: null);

    cut.FindAll("[data-testid=won-ribbon]").Should().BeEmpty();
    cut.FindAll("[data-testid=won-cross]").Should().BeEmpty();
  }

  // ---- The nativity on the hand result ----

  [Theory]
  [MemberData(nameof(Styles))]
  public void DrawTheNativityInTheHandSummarysCorner(string style)
  {
    var cut = OpenGame(Scored(), Look(style));

    var nativity = cut.Find("[data-testid=hand-summary] [data-testid=summary-nativity]");
    nativity.GetAttribute("aria-hidden").Should().Be("true");
    nativity.GetAttribute("data-style").Should().Be(style);
    nativity.ClassList.Should().Contain("corner-right", "the top-right corner, the holly or star has the top-left");
    nativity.QuerySelectorAll("path").Should().HaveCount(SeasonArt.Nativity.Length);
  }

  [Fact]
  public void LeaveTheHandSummaryWithoutTheNativityOutOfSeason() =>
    OpenGame(Scored(), look: null).FindAll("[data-testid=summary-nativity]").Should().BeEmpty();

  // ---- The wise men behind the landing page ----

  [Theory]
  [MemberData(nameof(Styles))]
  public void LetTheWiseMenCrossBehindTheLandingPage(string style)
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Look(style)));

    var wise = cut.Find("[data-testid=wise-men]");
    wise.GetAttribute("aria-hidden").Should().Be("true");
    wise.GetAttribute("data-style").Should().Be(style);
    wise.QuerySelectorAll("svg.king").Should().HaveCount(3);
    wise.QuerySelector("svg.guiding-star").Should().NotBeNull("they follow the star");
  }

  /// <summary>They walk (the owner's request): each camel steps on four legs that bend at the knee, under a rider in a
  /// robe that swings, carrying his gift.</summary>
  [Theory]
  [MemberData(nameof(Styles))]
  public void WalkTheWiseMenOnLegsThatStep(string style)
  {
    var wise = Render<Home>(p => p.AddCascadingValue(Look(style))).Find("[data-testid=wise-men]");

    foreach (var king in wise.QuerySelectorAll("svg.king"))
    {
      king.QuerySelectorAll(".leg").Should().HaveCount(4, "a camel steps on four legs");
      king.QuerySelectorAll(".leg.near").Should().HaveCount(2, "a pace: the near pair together");
      king.QuerySelectorAll(".leg.far").Should().HaveCount(2, "and the far pair half a stride later");
      king.QuerySelectorAll(".leg .shin").Should().HaveCount(4, "each bending at the knee");
      king.QuerySelector(".rider .robe").Should().NotBeNull("a robe that swings");
      king.QuerySelector(".rider .arm .gift").Should().NotBeNull("a gift carried in the hand");
    }
  }

  [Fact]
  public void KeepEachKingOutOfStepWithTheOthers()
  {
    var kings = Render<Home>(p => p.AddCascadingValue(Folk)).FindAll("[data-testid=wise-men] svg.king");

    kings.Select(k => System.Text.RegularExpressions.Regex.Match(k.GetAttribute("style")!, @"--phase:\s*([^;]+)").Groups[1].Value)
      .Should().OnlyHaveUniqueItems().And.HaveCount(3).And.NotContain("");
  }

  [Fact]
  public void BringEachKingHisOwnGift()
  {
    var kings = Render<Home>(p => p.AddCascadingValue(Folk)).FindAll("[data-testid=wise-men] svg.king");

    kings.Select(k => k.QuerySelector(".gift")!.InnerHtml).Should().OnlyHaveUniqueItems("gold, frankincense and myrrh");
  }

  [Fact]
  public void LeaveTheLandingPageWithoutTheWiseMenOutOfSeason() =>
    Render<Home>().FindAll("[data-testid=wise-men]").Should().BeEmpty();

  // ---- The crosses (the owner's request): one on the landing page, one in the felt's other top corner ----

  [Theory]
  [MemberData(nameof(Styles))]
  public void StandASmallCrossOnTheLandingPage(string style)
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Look(style)));

    var cross = cut.Find("[data-testid=landing-cross]");
    cross.GetAttribute("aria-hidden").Should().Be("true");
    cross.GetAttribute("data-style").Should().Be(style);
    cross.QuerySelector("path")!.GetAttribute("d").Should().Be(SeasonArt.Cross);
  }

  [Fact]
  public void LeaveTheLandingPageWithoutTheCrossOutOfSeason() =>
    Render<Home>().FindAll("[data-testid=landing-cross]").Should().BeEmpty();

  [Theory]
  [MemberData(nameof(Styles))]
  public void PinASmallCrossInTheFeltsOtherTopCorner(string style)
  {
    var cut = OpenGame(AnasTurnToFollowSpades(), Look(style));

    var cross = cut.Find("[data-testid=table] > [data-testid=felt-cross]");
    cross.GetAttribute("aria-hidden").Should().Be("true");
    cross.GetAttribute("data-style").Should().Be(style);
    cross.ClassList.Should().Contain("felt-corner-right", "the top-right corner: the holly or star keeps the top-left");
    cross.QuerySelector("path")!.GetAttribute("d").Should().Be(SeasonArt.Cross);
  }

  [Fact]
  public void LeaveTheFeltWithoutTheCrossOutOfSeason() =>
    OpenGame(AnasTurnToFollowSpades(), look: null).FindAll("[data-testid=felt-cross]").Should().BeEmpty();

  // ---- Through the provider: the flag and the calendar decide ----

  [Fact]
  public void DeckTheTableThroughTheProviderInDecemberWithTheFlagOn()
  {
    var cut = TableInTheProvider();

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=felt-garland]").Should().HaveCount(1));
    cut.FindAll("[data-testid=felt-snow]").Should().HaveCount(1);
    cut.FindAll("[data-testid=santa-hat]").Should().HaveCount(3);
    cut.FindAll("[data-testid=felt-cross]").Should().HaveCount(1);
  }

  [Fact]
  public void LeaveTheTableBareInDecemberWithTheFlagOff()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = false });

    var cut = TableInTheProvider();

    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Playing"));
    cut.FindAll("[data-testid=felt-garland]").Should().BeEmpty();
    cut.FindAll("[data-testid=felt-snow]").Should().BeEmpty();
    cut.FindAll("[data-testid=santa-hat]").Should().BeEmpty();
    cut.FindAll("[data-testid=felt-cross]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheTableBareInJuly()
  {
    Services.AddSingleton(new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 7, 14, 12, 0, 0, TimeSpan.Zero))));

    var cut = TableInTheProvider();

    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Playing"));
    cut.FindAll("[data-testid=felt-garland]").Should().BeEmpty();
    cut.FindAll("[data-testid=santa-hat]").Should().BeEmpty();
    cut.FindAll("[data-testid=felt-cross]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheWiseMenHomeWithTheFlagOff()
  {
    var on = Render<HossThemeProvider>(p => p.AddChildContent<Home>());
    on.FindAll("[data-testid=wise-men]").Should().HaveCount(1, "the harness's clock reads December");
    on.FindAll("[data-testid=landing-cross]").Should().HaveCount(1);

    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = false });

    on.WaitForAssertion(() => on.FindAll("[data-testid=wise-men]").Should().BeEmpty());
    on.FindAll("[data-testid=landing-cross]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheLandingPageWithoutTheCrossInJuly()
  {
    Services.AddSingleton(new SeasonCalendar(new FixedTime(new DateTimeOffset(2026, 7, 14, 12, 0, 0, TimeSpan.Zero))));

    Render<HossThemeProvider>(p => p.AddChildContent<Home>()).FindAll("[data-testid=landing-cross]").Should().BeEmpty();
  }

  // ---- The season's tokens ----

  [Theory]
  [MemberData(nameof(Themes))]
  public void WrapTheFaceDownCardsLikePresents(string name)
  {
    var theme = HossThemes.All.Single(t => t.Name == name);

    theme.Christmas!.CardBack.Should().StartWith("linear-gradient(90deg,", "a ribbon down the middle")
      .And.Contain("linear-gradient(0deg,", "and one across, tied over the snowy paper");
  }

  public static TheoryData<string> Themes => [.. HossThemes.All.Select(t => t.Name)];

  private IRenderedComponent<HossThemeProvider> TableInTheProvider()
  {
    Api.Game = AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    return Render<HossThemeProvider>(p => p.AddChildContent<Game>(g => g.Add(x => x.GameId, Code)));
  }

  /// <summary>The trick Ana completed with K♠: Dee's A♠ took it, Dee leads the next one.</summary>
  private static GameResponse DeeTookTheTrick() =>
    Playing(hand: ["JH", "JD", "AH", "10S"], current: 3, leader: 3, plays: [],
      last: new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S")), new(3, Card.Parse("AS")), new(0, Card.Parse("KS"))], WonBy: 3))
    with { TricksTaken = new TricksView(NorthSouth: 0, EastWest: 2) };

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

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
