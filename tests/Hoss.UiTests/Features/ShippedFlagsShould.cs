using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Layout;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Features;

/// <summary>
/// The three shipped features behind their flags (docs/feature-flags.md): on by default, so nothing changes until the
/// owner switches one off; off, each falls back as the flag's summary says, and a change reaches an open page at once.
/// </summary>
public sealed class ShippedFlagsShould : UiTest
{
  private const int Ana = 1;

  private void Off(string flag) => Flags.Set(new Dictionary<string, bool> { [flag] = false });

  // ---- Music: off hides the switch and plays nothing, whatever the player chose ----

  private BunitJSModuleInterop Music()
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-music.js");
    module.SetupVoid("want", _ => true).SetVoidResult();
    Settings.MarkRecalled();   // as SettingsKeeper does once the device's stored choice is read
    return module;
  }

  private static IEnumerable<object?> Asked(BunitJSModuleInterop module) =>
    module.Invocations.Where(i => i.Identifier == "want").Select(i => i.Arguments[0]);

  private IRenderedComponent<SettingsSheet> Sheet() => Render<SettingsSheet>(p => p.Add(s => s.Open, true));

  [Fact]
  public void ShowTheMusicSwitchWhileTheMusicFlagIsOn()
  {
    Sheet().FindAll("[data-testid=switch-music]").Should().HaveCount(1);
  }

  [Fact]
  public void HideTheMusicSwitchWhileTheMusicFlagIsOff()
  {
    Off(HossFeatures.Music);

    Sheet().FindAll("[data-testid=switch-music]").Should().BeEmpty();
  }

  [Fact]
  public void PlayNoMusicWhileTheMusicFlagIsOffEvenWithTheSwitchOn()
  {
    Off(HossFeatures.Music);
    var module = Music();
    var cut = Render<MusicPlayer>();

    cut.InvokeAsync(() => Settings.SetMusic(true));
    cut.Render();

    module.Invocations.Should().BeEmpty("the flag silences the music whatever the switch says: nothing is loaded");
  }

  [Fact]
  public void StopTheMusicWhenTheMusicFlagIsSwitchedOff()
  {
    var module = Music();
    var cut = Render<MusicPlayer>();
    cut.InvokeAsync(() => Settings.SetMusic(true));
    cut.WaitForAssertion(() => Asked(module).Should().Equal("brass-rail-waltz"));

    Off(HossFeatures.Music);

    cut.WaitForAssertion(() => Asked(module).Should().Equal(new object?[] { "brass-rail-waltz", null }));
  }

  // ---- ThemeSounds: off plays neon's set on every theme ----

  private BunitJSModuleInterop Feedback()
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-feedback.js");
    module.SetupVoid("play", _ => true).SetVoidResult();
    module.SetupVoid("want", _ => true).SetVoidResult();
    return module;
  }

  private IRenderedComponent<Game> Table(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private string PlayedSet()
  {
    var module = Feedback();
    var cut = Table(AnasTurnToFollowSpades() with { CurrentSeat = 1 });
    Api.Game = AnasTurnToFollowSpades();
    cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    return (string)module.VerifyInvoke("play").Arguments[2]!;
  }

  [Fact]
  public void PlayTheWoodenTablesOwnSoundsWhileThemeSoundsIsOn()
  {
    PlayedSet().Should().Be("wood");
  }

  [Fact]
  public void PlayNeonsSoundsOnTheWoodenTableWhileThemeSoundsIsOff()
  {
    Off(HossFeatures.ThemeSounds);

    PlayedSet().Should().Be("neon", "with ThemeSounds off every theme plays the one arcade set");
  }

  // ---- Christmas: off means no seasonal layer, even in December ----

  private IRenderedComponent<HossThemeProvider> LogoInTheProvider() =>
    Render<HossThemeProvider>(p => p.AddChildContent<Logo>());

  [Fact]
  public void DressUpForChristmasInDecemberWhileTheFlagIsOn()
  {
    LogoInTheProvider().FindAll("[data-testid=logo-season]").Should().HaveCount(1, "the harness's clock reads December");
  }

  [Fact]
  public void LeaveChristmasOutInDecemberWhileTheFlagIsOff()
  {
    Off(HossFeatures.Christmas);

    var cut = LogoInTheProvider();

    cut.FindAll("[data-testid=logo-season]").Should().BeEmpty();
    cut.FindAll("style#hoss-season").Should().BeEmpty();
  }

  [Fact]
  public void TakeChristmasDownWhenTheFlagIsSwitchedOff()
  {
    var cut = LogoInTheProvider();
    cut.FindAll("[data-testid=logo-season]").Should().HaveCount(1);

    Off(HossFeatures.Christmas);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=logo-season]").Should().BeEmpty());
  }
}
