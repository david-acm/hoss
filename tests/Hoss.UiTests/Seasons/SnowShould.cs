using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Seasons;

/// <summary>
/// The season's snow with depth and volume: the landing page's and the lobby's snowfall in three layers (far, middle,
/// near) that follow the device's tilt through wwwroot/hoss-snow.js, every flake with a highlight over its body, and a
/// cap of snow along the top edge of the main buttons and tiles of the landing page and the lobby. Nothing out of season.
/// </summary>
public sealed class SnowShould : UiTest
{
  private const string Module = "./_content/Hoss.Ui/hoss-snow.js";
  private static readonly SeasonLook Folk = new(Season.Christmas, SeasonStyle.Folk);
  private static readonly SeasonLook Arcade = new(Season.Christmas, SeasonStyle.Arcade);

  [Fact]
  public void FallInThreeDepthsBehindTheLandingPage()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var layers = cut.FindAll("[data-testid=snowfall] > .layer");
    layers.Select(l => l.GetAttribute("data-depth")).Should().Equal(["far", "mid", "near"], "drawn back to front");
    layers.Should().OnlyContain(l => l.QuerySelectorAll("svg.flake").Length > 0);
    cut.FindAll("[data-testid=snowfall] > .layer svg.flake").Count.Should().BeInRange(16, 32, "more snow than before, still not a blizzard");
  }

  [Fact]
  public void KeepAFixedHandOfFlakesForTheBlizzard()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var storm = cut.Find("[data-testid=snowfall] > [data-depth=storm]");
    storm.ClassList.Should().NotContain("layer", "not one of the three depths of the everyday snow");
    storm.QuerySelectorAll("svg.flake").Length.Should().BeInRange(28, 40, "drawn once, shown only in a blizzard (hoss-blizzard.js)");
    storm.GetAttribute("data-shift").Should().NotBeNullOrEmpty("it leans with the tilt like the others");
  }

  [Fact]
  public void BlowBigNearFlakesAndAHazeInTheBlizzard()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var gust = cut.Find("[data-testid=snowfall] > [data-depth=gust]");
    gust.QuerySelectorAll("svg.flake").Length.Should().BeInRange(8, 16, "a few big ones, close by");
    var near = Hoss.Ui.Components.Snowfall.Layers.Single(l => l.Depth == "near").Flakes;
    Hoss.Ui.Components.Snowfall.Gust.Flakes.Min(f => f.Size).Should().BeGreaterThan(near.Min(f => f.Size), "nearer than the near snow");
    Hoss.Ui.Components.Snowfall.Gust.Shift.Should().BeGreaterThan(Hoss.Ui.Components.Snowfall.Layers.Max(l => l.Shift));
    cut.FindAll("[data-testid=snowfall] > .veil").Should().ContainSingle("the haze, inside the snowfall: behind the page");
  }

  [Fact]
  public void DrawTheNearFlakesBiggerThanTheFarOnes()
  {
    var far = Hoss.Ui.Components.Snowfall.Layers.Single(l => l.Depth == "far").Flakes;
    var near = Hoss.Ui.Components.Snowfall.Layers.Single(l => l.Depth == "near").Flakes;

    near.Min(f => f.Size).Should().BeGreaterThan(far.Max(f => f.Size), "nearer flakes look bigger");
    near.Min(f => f.Seconds).Should().BeLessThan(far.Min(f => f.Seconds), "and fall faster");
  }

  [Fact]
  public void GiveEveryFallingFlakeAHighlight()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Arcade));

    cut.FindAll("[data-testid=snowfall] svg.flake").Should().OnlyContain(f =>
      f.QuerySelector("path.body") != null && f.QuerySelector("path.shine") != null);
  }

  [Fact]
  public void GiveTheFeltsFlakesAHighlight()
  {
    Api.Game = Dealt(Hoss.Domain.GameStage.Bidding);
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code).AddCascadingValue(Folk));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=felt-snow] svg.flake").Should().HaveCount(9));
    cut.FindAll("[data-testid=felt-snow] svg.flake").Should().OnlyContain(f => f.QuerySelector("path.shine") != null);
  }

  [Fact]
  public void GiveTheWinnersSnowflakesAHighlight()
  {
    Api.Game = Won();
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code).AddCascadingValue(Folk));

    cut.WaitForAssertion(() => cut.Find("[data-testid=won-season]"));
    var flakes = cut.FindAll("[data-testid=won-season] .flake");
    flakes.Should().HaveCount(2, "one on each side of the crown");
    flakes.Should().OnlyContain(f => f.QuerySelector("path.body") != null && f.QuerySelector("path.shine") != null);
  }

  [Fact]
  public void TiltTheSnowWithTheDevice()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetVoidResult();

    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    cut.WaitForAssertion(() => module.VerifyInvoke("start"));
  }

  [Fact]
  public void HaveTheAppAskForTheTiltAsTheSnowStarts()
  {
    var asked = 0;
    Services.AddSingleton(new MotionAccess(() => { asked++; return Task.CompletedTask; }));
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetVoidResult();

    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    cut.WaitForAssertion(() => asked.Should().Be(1, "the app answers for its web view: no tap, no prompt"));
    module.VerifyInvoke("start");
  }

  [Fact]
  public void AskTheAppForNoTiltOutOfSeason()
  {
    var asked = 0;
    Services.AddSingleton(new MotionAccess(() => { asked++; return Task.CompletedTask; }));

    Render<Home>();

    asked.Should().Be(0);
  }

  [Fact]
  public void LetTheSnowFallWhenTheAppCannotAsk()
  {
    Services.AddSingleton(new MotionAccess(() => throw new InvalidOperationException("no web view yet")));

    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    cut.FindAll("[data-testid=snowfall] svg.flake").Should().NotBeEmpty();
  }

  [Fact]
  public async Task StopFollowingTheTiltWhenThePageGoes()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetVoidResult();
    module.SetupVoid("stop", _ => true).SetVoidResult();
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));
    cut.WaitForAssertion(() => module.VerifyInvoke("start"));

    await DisposeComponentsAsync();

    module.VerifyInvoke("stop");
  }

  [Fact]
  public void LetTheSnowFallWhenTheTiltCannotStart()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetException(new Microsoft.JSInterop.JSException("no orientation here"));

    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    cut.WaitForAssertion(() => module.VerifyInvoke("start"));
    cut.FindAll("[data-testid=snowfall] svg.flake").Should().NotBeEmpty();
  }

  [Fact]
  public async Task LeaveQuietlyWhenThePageIsAlreadyGone()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("start", _ => true).SetVoidResult();
    module.SetupVoid("stop", _ => true).SetException(new Microsoft.JSInterop.JSDisconnectedException("circuit gone"));
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));
    cut.WaitForAssertion(() => module.VerifyInvoke("start"));

    var leave = async () => await DisposeComponentsAsync();

    await leave.Should().NotThrowAsync();
  }

  [Fact]
  public async Task HaveNothingToStopOutOfSeason()
  {
    Render<Home>();

    var leave = async () => await DisposeComponentsAsync();

    await leave.Should().NotThrowAsync();
    JSInterop.Invocations.Should().NotContain(i => i.Identifier == "stop");
  }

  [Fact]
  public void ReadNoTiltOutOfSeason()
  {
    Render<Home>();

    JSInterop.Invocations.Where(i => i.Identifier == "import" && i.Arguments.Contains(Module)).Should().BeEmpty();
  }

  [Theory]
  [InlineData("play-friends")]
  [InlineData("play-bots")]
  public void CapTheLandingTilesWithSnow(string tile)
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var cap = cut.Find($"[data-testid={tile}] [data-testid=snow-cap]");
    cap.GetAttribute("aria-hidden").Should().Be("true");
    cap.GetAttribute("data-season").Should().Be("christmas");
    cap.GetAttribute("data-style").Should().Be("folk");
  }

  [Fact]
  public void CapTheJoinButtonWithSnow()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Arcade));

    cut.Find("[data-testid=show-join]").Click();

    cut.Find("[data-testid=join-by-code] [data-testid=snow-cap]").GetAttribute("data-style").Should().Be("arcade");
  }

  [Theory]
  [InlineData("play-friends")]
  [InlineData("play-bots")]
  public void GiveTheSnowOnATileVolume(string tile)
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var drift = cut.Find($"[data-testid={tile}] [data-testid=snow-cap] svg.drift");
    drift.QuerySelectorAll("linearGradient stop").Length.Should().BeGreaterThanOrEqualTo(3, "lit on top, shaded underneath");
    drift.QuerySelectorAll("path.underside").Length.Should().Be(1, "a shaded underside below the lip");
    drift.QuerySelectorAll("path.body").Length.Should().Be(1);
    drift.QuerySelectorAll("path.lit").Length.Should().BeGreaterThanOrEqualTo(2, "the light catches each mound");
    drift.QuerySelectorAll("path.shine").Length.Should().Be(1);
  }

  [Theory]
  [InlineData("play-friends")]
  [InlineData("play-bots")]
  public void LetTheDriftSagOverOneCornerAndDownTheSide(string tile)
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));
    var cap = cut.Find($"[data-testid={tile}] [data-testid=snow-cap]");

    var tongues = cap.QuerySelectorAll("[data-part=tongue]");
    tongues.Should().ContainSingle("one tongue of the drift slides over one side, never stamped on both");
    tongues[0].GetAttribute("data-side").Should().BeOneOf("left", "right");
    cap.QuerySelectorAll("[data-part=run], [data-part=bead]").Should().BeEmpty("no thin strip or bead bolted on beside the drift");
  }

  [Theory]
  [InlineData("play-friends")]
  [InlineData("play-bots")]
  public void ShadeTheTongueLikeTheDriftItGrowsFrom(string tile)
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));
    var cap = cut.Find($"[data-testid={tile}] [data-testid=snow-cap]");
    var tongue = cap.QuerySelector("[data-part=tongue]")!;

    tongue.QuerySelectorAll("path.underside").Length.Should().Be(1, "the same shaded underside as the drift");
    tongue.QuerySelectorAll("path.lit").Length.Should().BeGreaterThanOrEqualTo(2, "light on its lumps, as on the drift's mounds");
    tongue.QuerySelectorAll(".shine").Should().BeEmpty("no separate stroke drawn along it");
    tongue.QuerySelectorAll("path.body").Should().ContainSingle("one body: the slump and its drop in one shape");

    // The same light from above, in the same pixels: drift and tongue shade alike where they meet, so no seam shows.
    var gradients = cap.QuerySelectorAll("linearGradient");
    var driftFill = cap.QuerySelector("svg.drift path.body")!.GetAttribute("fill");
    var tongueFill = tongue.QuerySelector("path.body")!.GetAttribute("fill");
    var driftShade = gradients.Single(g => driftFill == $"url(#{g.Id})");
    var tongueShade = gradients.Single(g => tongueFill == $"url(#{g.Id})");
    driftShade.GetAttribute("gradientUnits").Should().Be("userSpaceOnUse");
    tongueShade.GetAttribute("gradientUnits").Should().Be("userSpaceOnUse");
    tongueShade.QuerySelectorAll("stop").Select(t => t.ClassName)
      .Should().Equal(driftShade.QuerySelectorAll("stop").Select(t => t.ClassName));
  }

  [Fact]
  public void SagTheDriftDifferentlyFromButtonToButton()
  {
    var slumps = Enumerable.Range(0, 3).Select(variant =>
      Render<Hoss.Ui.Components.SnowCap>(p => p.Add(c => c.Variant, variant).AddCascadingValue(Folk))
        .Find("[data-part=tongue] path.body").GetAttribute("d")).ToList();

    slumps.Should().OnlyHaveUniqueItems("each variant slumps its own way");
  }

  [Fact]
  public void VaryTheSnowFromTileToTile()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var friends = cut.Find("[data-testid=play-friends] [data-testid=snow-cap]");
    var bots = cut.Find("[data-testid=play-bots] [data-testid=snow-cap]");

    friends.GetAttribute("data-variant").Should().NotBe(bots.GetAttribute("data-variant"), "two drifts side by side never look stamped");
    friends.QuerySelector("[data-part=tongue]")!.GetAttribute("data-side")
      .Should().NotBe(bots.QuerySelector("[data-part=tongue]")!.GetAttribute("data-side"), "the snow slides down a different side");
  }

  [Fact]
  public void KeepEachDriftsShadingToItself()
  {
    var cut = Render<Home>(p => p.AddCascadingValue(Folk));

    var ids = cut.FindAll("[data-testid=snow-cap] linearGradient").Select(g => g.Id).ToList();

    ids.Should().OnlyHaveUniqueItems("a gradient id shared across buttons would paint one button's snow from another's");
    ids.Should().HaveCountGreaterThanOrEqualTo(4, "a drift and its tongue on each tile");
  }

  [Fact]
  public void VaryTheSnowOnTheLobbysTwoJoinButtons()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}");

    var cut = Render<Hoss.Ui.Pages.Lobby>(p => p.Add(l => l.GameId, Code).AddCascadingValue(Arcade));

    cut.WaitForAssertion(() => cut.Find("[data-testid=join-EastWest] [data-testid=snow-cap]"));
    cut.Find("[data-testid=join-NorthSouth] [data-testid=snow-cap]").GetAttribute("data-variant")
      .Should().NotBe(cut.Find("[data-testid=join-EastWest] [data-testid=snow-cap]").GetAttribute("data-variant"));
  }

  [Fact]
  public void LeaveTheLandingButtonsPlainOutOfSeason()
  {
    var cut = Render<Home>();
    cut.Find("[data-testid=show-join]").Click();

    cut.FindAll("[data-testid=snow-cap]").Should().BeEmpty();
  }

  [Fact]
  public void CapTheLobbysJoinButtonsWithSnow()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}");

    var cut = Render<Hoss.Ui.Pages.Lobby>(p => p.Add(l => l.GameId, Code).AddCascadingValue(Folk));

    cut.WaitForAssertion(() => cut.Find("[data-testid=join-EastWest] [data-testid=snow-cap]"));
    cut.Find("[data-testid=join-NorthSouth] [data-testid=snow-cap]");
  }

  [Fact]
  public void CapTheReadyButtonWithSnow()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}?playerId=1");

    var cut = Render<Hoss.Ui.Pages.Lobby>(p => p.Add(l => l.GameId, Code).AddCascadingValue(Arcade));

    cut.WaitForAssertion(() => cut.Find("[data-testid=ready] [data-testid=snow-cap]").GetAttribute("data-style").Should().Be("arcade"));
  }

  [Fact]
  public void LeaveTheLobbysButtonsPlainOutOfSeason()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Navigation.NavigateTo($"/games/{Code}?playerId=1");

    var cut = Render<Hoss.Ui.Pages.Lobby>(p => p.Add(l => l.GameId, Code));

    cut.WaitForAssertion(() => cut.Find("[data-testid=ready]"));
    cut.FindAll("[data-testid=snow-cap]").Should().BeEmpty();
  }
}
