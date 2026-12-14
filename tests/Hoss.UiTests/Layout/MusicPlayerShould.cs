using Hoss.Ui.Layout;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The background music: one tune per theme, asked of hoss-music.js only while the Music switch is on (off by default),
/// swapped when the theme changes, stopped when Music is turned off. The module does the fetching, looping, fading and
/// ducking; here only what the page asks of it.
/// </summary>
public sealed class MusicPlayerShould : UiTest
{
  private const string Module = "./_content/Hoss.Ui/hoss-music.js";

  private BunitJSModuleInterop Music()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("want", _ => true).SetVoidResult();
    return module;
  }

  private ThemeService Themes => Services.GetRequiredService<ThemeService>();

  private static IEnumerable<object?> Asked(BunitJSModuleInterop module) =>
    module.Invocations.Where(i => i.Identifier == "want").Select(i => i.Arguments[0]);

  [Fact]
  public void LeaveTheMusicAloneWhileTheSwitchIsOff()
  {
    var module = Music();

    var cut = Render<MusicPlayer>();
    cut.Render();

    Settings.Music.Should().BeFalse("music is off by default");
    module.Invocations.Should().BeEmpty("nothing is loaded or played until the player turns Music on");
  }

  [Fact]
  public void PlayTheWoodenTablesTuneWhenMusicIsTurnedOn()
  {
    var module = Music();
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

  [Fact]
  public void SitInTheLayoutOfEveryPage()
  {
    File.ReadAllText(Path.Combine(Repository.Root(), "src", "Hoss.Ui", "Layout", "MainLayout.razor"))
      .Should().Contain("<MusicPlayer />", "the music plays on the landing page, the lobby and the table");
  }
}
