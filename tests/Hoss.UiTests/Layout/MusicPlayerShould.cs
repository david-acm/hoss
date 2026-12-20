using Hoss.Features.GetFeatures;
using Hoss.Ui.Layout;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The background music: one tune per theme, asked of hoss-music.js only while the Music switch is on (on by default),
/// swapped when the theme changes, stopped when Music is turned off; in the Christmas season the theme's carols instead. The module does the fetching, looping, fading and
/// ducking; here only what the page asks of it.
/// </summary>
public sealed class MusicPlayerShould : UiTest
{
  private const string Module = "./_content/Hoss.Ui/hoss-music.js";

  private BunitJSModuleInterop Music()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("want", _ => true).SetVoidResult();
    Settings.MarkRecalled();   // as SettingsKeeper does once the device's stored choice is read
    return module;
  }

  private ThemeService Themes => Services.GetRequiredService<ThemeService>();

  private static IEnumerable<object?> Asked(BunitJSModuleInterop module) =>
    module.Invocations.Where(i => i.Identifier == "want").Select(i => i.Arguments[0]);

  [Fact]
  public void LeaveTheMusicAloneWhileTheSwitchIsOff()
  {
    var module = Music();
    Settings.SetMusic(false);

    var cut = Render<MusicPlayer>();
    cut.Render();

    module.Invocations.Should().BeEmpty("nothing is loaded or played while the player has Music off");
  }

  [Fact]
  public void AskForTheWoodenTablesTuneByDefault()
  {
    var module = Music();

    var cut = Render<MusicPlayer>();

    Settings.Music.Should().BeTrue("music is on until the player turns it off");
    cut.WaitForAssertion(() => Asked(module).Should().Equal(["brass-rail-waltz"], "the module starts it on the first tap"));
  }

  [Fact]
  public void WaitForTheDevicesStoredChoiceBeforeAskingForATune()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("want", _ => true).SetVoidResult();

    var cut = Render<MusicPlayer>();
    cut.Render();

    module.Invocations.Should().BeEmpty("a player who turned the music off must not hear it start before that is read back");
  }

  [Fact]
  public void StayQuietWhenTheStoredChoiceIsMusicOff()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("want", _ => true).SetVoidResult();
    var cut = Render<MusicPlayer>();

    cut.InvokeAsync(() =>
    {
      Settings.SetMusic(false);   // SettingsKeeper: the stored choice, then the mark
      Settings.MarkRecalled();
    });
    cut.Render();

    module.Invocations.Should().BeEmpty();
  }

  [Fact]
  public void PlayTheWoodenTablesTuneWhenMusicIsTurnedOn()
  {
    var module = Music();
    Settings.SetMusic(false);
    var cut = Render<MusicPlayer>();

    cut.InvokeAsync(() => Settings.SetMusic(true));

    cut.WaitForAssertion(() => Asked(module).Should().Equal("brass-rail-waltz"));
  }

  [Fact]
  public void SwapTheTuneWhenTheThemeChanges()
  {
    var module = Music();
    var cut = Render<MusicPlayer>();
    cut.InvokeAsync(() => Settings.SetMusic(true));
    cut.WaitForAssertion(() => Asked(module).Should().Equal("brass-rail-waltz"));

    cut.InvokeAsync(() => Themes.Select("neon"));

    cut.WaitForAssertion(() => Asked(module).Should().Equal("brass-rail-waltz", "night-shift"));
  }

  [Fact]
  public void StopTheMusicWhenItIsTurnedOff()
  {
    var module = Music();
    var cut = Render<MusicPlayer>();
    cut.InvokeAsync(() => Settings.SetMusic(true));
    cut.WaitForAssertion(() => Asked(module).Should().HaveCount(1));

    cut.InvokeAsync(() => Settings.SetMusic(false));

    cut.WaitForAssertion(() => Asked(module).Should().Equal(new object?[] { "brass-rail-waltz", null }));
  }

  [Fact]
  public void AskOnlyOnceForTheSameTune()
  {
    var module = Music();
    var cut = Render<MusicPlayer>();
    cut.InvokeAsync(() => Settings.SetMusic(true));
    cut.WaitForAssertion(() => Asked(module).Should().HaveCount(1));

    cut.InvokeAsync(() => Settings.SetGuided(true));
    cut.InvokeAsync(() => Themes.Select("wood"));
    cut.Render();

    Asked(module).Should().HaveCount(1, "a change that keeps the tune asks nothing");
  }

  [Fact]
  public void KeepThePageAndAskAgainWhenTheBrowserHasNoAudio()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("want", _ => true).SetException(new Microsoft.JSInterop.JSException("no audio here"));
    Settings.MarkRecalled();
    Settings.SetMusic(false);
    var cut = Render<MusicPlayer>();

    cut.InvokeAsync(() => Settings.SetMusic(true));
    cut.WaitForAssertion(() => Asked(module).Should().HaveCount(1));
    cut.InvokeAsync(() => Settings.SetGuided(true));

    cut.WaitForAssertion(() => Asked(module).Should().HaveCount(2, "it was never told, so it is told on the next change"));
  }

  [Theory]
  [InlineData("wood", "brass-rail-waltz")]
  [InlineData("neon", "night-shift")]
  public void GiveEachThemeItsOwnTune(string theme, string tune)
  {
    ThemeMusic.For(theme).Should().Be(tune);
  }

  [Fact]
  public void GiveEveryThemeATune()
  {
    HossThemes.All.Select(t => ThemeMusic.For(t.Name)).Should().OnlyHaveUniqueItems().And.OnlyContain(t => ThemeMusic.Tunes.Contains(t));
  }

  [Theory]
  [InlineData("wood", "christmas-folk")]
  [InlineData("neon", "christmas-arcade")]
  public void PlayTheThemesCarolsInSeason(string theme, string carols)
  {
    var module = Music();
    Themes.Select(theme);
    var cut = Render<MusicPlayer>(p => p.AddCascadingValue(Themes.Current.LookFor(Season.Christmas)!));

    cut.InvokeAsync(() => Settings.SetMusic(true));

    cut.WaitForAssertion(() => Asked(module).Should().Equal(carols));
  }

  [Fact]
  public void TurnToTheCarolsWhenTheSeasonIsSwitchedOnAndBackWhenItIsOff()
  {
    var module = Music();
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = false });
    var cut = Render<HossThemeProvider>(p => p.AddChildContent<MusicPlayer>());
    cut.InvokeAsync(() => Settings.SetMusic(true));
    cut.WaitForAssertion(() => Asked(module).Should().Equal("brass-rail-waltz"));

    cut.InvokeAsync(() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = true }));
    cut.WaitForAssertion(() => Asked(module).Should().Equal("brass-rail-waltz", "christmas-folk"));

    cut.InvokeAsync(() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.Christmas] = false }));
    cut.WaitForAssertion(() => Asked(module).Should().Equal("brass-rail-waltz", "christmas-folk", "brass-rail-waltz"));
  }

  [Theory]
  [InlineData(SeasonStyle.Folk, "christmas-folk", new[] { "silent-night-folk", "deck-the-halls-folk", "jingle-bells-folk" })]
  [InlineData(SeasonStyle.Arcade, "christmas-arcade", new[] { "silent-night-arcade", "deck-the-halls-arcade", "jingle-bells-arcade" })]
  public void ArrangeTheThreeCarolsInEachStyle(SeasonStyle style, string playlist, string[] carols)
  {
    ThemeMusic.For(style == SeasonStyle.Folk ? "wood" : "neon", new SeasonLook(Season.Christmas, style)).Should().Be(playlist);
    ThemeMusic.Carols(style).Should().Equal(carols);
    ThemeMusic.Tunes.Should().Contain(carols);
  }

  [Fact]
  public void SitInTheLayoutOfEveryPage()
  {
    File.ReadAllText(Path.Combine(Repository.Root(), "src", "Hoss.Ui", "Layout", "MainLayout.razor"))
      .Should().Contain("<MusicPlayer />", "the music plays on the landing page, the lobby and the table");
  }
}
