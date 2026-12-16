using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The Sound, Vibration and Music choices are remembered on this device (localStorage <c>hoss-settings</c>): nothing
/// stored means the defaults (Sound, Vibration and Music on); a stored choice wins when a page loads (a player who turned
/// Music off keeps it off); flipping a switch writes it.
/// </summary>
public sealed class SettingsKeeperShould : UiTest
{
  private void Stored(string? json) =>
    JSInterop.Setup<string?>("localStorage.getItem", SettingsMemory.StorageKey).SetResult(json);

  private IEnumerable<string?> Writes() =>
    JSInterop.Invocations.Where(i => i.Identifier == "localStorage.setItem").Select(i => i.Arguments[1] as string);

  [Fact]
  public void KeepTheDefaultsWhenNothingIsStored()
  {
    Stored(null);

    Render<SettingsKeeper>();

    Settings.Sound.Should().BeTrue();
    Settings.Vibration.Should().BeTrue();
    Writes().Should().BeEmpty("nothing is written until the player chooses");
  }

  [Fact]
  public void BringBackAChoiceMadeOnAnEarlierVisit()
  {
    Stored("""{"sound":false,"vibration":false}""");

    var cut = Render<SettingsKeeper>();

    cut.WaitForAssertion(() => Settings.Sound.Should().BeFalse());
    Settings.Vibration.Should().BeFalse();
    Writes().Should().BeEmpty("reading the choice back is not a new choice");
  }

  [Fact]
  public void KeepTheOtherDefaultWhenOnlyOneSwitchWasStored()
  {
    Stored("""{"sound":false}""");

    var cut = Render<SettingsKeeper>();

    cut.WaitForAssertion(() => Settings.Sound.Should().BeFalse());
    Settings.Vibration.Should().BeTrue();
  }

  [Fact]
  public void KeepTheDefaultsWhenTheStoredValueIsNotOurs()
  {
    Stored("not json");

    Render<SettingsKeeper>();

    Settings.Sound.Should().BeTrue();
    Settings.Vibration.Should().BeTrue();
  }

  [Fact]
  public void RememberASwitchThePlayerFlips()
  {
    Stored(null);
    var cut = Render<SettingsKeeper>();

    cut.InvokeAsync(() => Settings.SetSound(false));

    cut.WaitForAssertion(() => Writes().Should().Equal("""{"sound":false,"vibration":true,"music":true}"""));
  }

  [Fact]
  public void KeepThePickedLanguageWhenASwitchIsWritten()
  {
    Stored("""{"sound":true,"vibration":true,"music":true,"language":"es"}""");
    var cut = Render<SettingsKeeper>();
    cut.WaitForAssertion(() => Settings.Recalled.Should().BeTrue());

    cut.InvokeAsync(() => Settings.SetVibration(false));

    cut.WaitForAssertion(() => Writes().Should().Equal("""{"sound":true,"vibration":false,"music":true,"language":"es"}"""));
  }

  [Fact]
  public void TurnMusicOnWhenNothingIsStored()
  {
    Stored(null);

    Render<SettingsKeeper>();

    Settings.Music.Should().BeTrue("music is on until the player turns it off (owner's decision)");
    Writes().Should().BeEmpty("the default is not a choice");
  }

  [Fact]
  public void MarkTheChoiceRecalledOnceItIsRead()
  {
    Stored("""{"sound":true,"vibration":true,"music":false}""");
    Settings.Recalled.Should().BeFalse();

    var cut = Render<SettingsKeeper>();

    cut.WaitForAssertion(() => Settings.Recalled.Should().BeTrue("the music may start now"));
    Settings.Music.Should().BeFalse("the stored choice was applied first");
  }

  [Fact]
  public void MarkTheChoiceRecalledWithoutStorage()
  {
    JSInterop.Setup<string?>("localStorage.getItem", SettingsMemory.StorageKey).SetException(new Microsoft.JSInterop.JSException("no storage"));

    var cut = Render<SettingsKeeper>();

    cut.WaitForAssertion(() => Settings.Recalled.Should().BeTrue("with nothing to read, the defaults hold"));
    Settings.Music.Should().BeTrue();
  }

  [Fact]
  public void TurnMusicOnForAChoiceStoredBeforeThereWasMusic()
  {
    Stored("""{"sound":false,"vibration":true}""");

    var cut = Render<SettingsKeeper>();

    cut.WaitForAssertion(() => Settings.Sound.Should().BeFalse());
    Settings.Music.Should().BeTrue("that player never chose about the music");
  }

  [Fact]
  public void KeepMusicOffForAPlayerWhoTurnedItOff()
  {
    Stored("""{"sound":true,"vibration":true,"music":false}""");

    var cut = Render<SettingsKeeper>();

    cut.WaitForAssertion(() => Settings.Music.Should().BeFalse("a remembered choice wins over the default"));
    Writes().Should().BeEmpty("reading the choice back is not a new choice");
  }

  [Fact]
  public void BringBackMusicTurnedOnOnAnEarlierVisit()
  {
    Stored("""{"sound":true,"vibration":true,"music":true}""");

    var cut = Render<SettingsKeeper>();

    cut.WaitForAssertion(() => Settings.Music.Should().BeTrue());
    Writes().Should().BeEmpty("reading the choice back is not a new choice");
  }

  [Fact]
  public void RememberMusicWhenThePlayerTurnsItOff()
  {
    Stored(null);
    var cut = Render<SettingsKeeper>();

    cut.InvokeAsync(() => Settings.SetMusic(false));

    cut.WaitForAssertion(() => Writes().Should().Equal("""{"sound":true,"vibration":true,"music":false}"""));
  }

  [Fact]
  public void RememberNothingForTheSwitchesThatAreNotKept()
  {
    Stored(null);
    var cut = Render<SettingsKeeper>();

    cut.InvokeAsync(() => Settings.SetGuided(true));

    Writes().Should().BeEmpty("Guided and Reactions are per visit");
  }

  [Fact]
  public void KeepTheDefaultsWithoutStorage()
  {
    JSInterop.Setup<string?>("localStorage.getItem", SettingsMemory.StorageKey).SetException(new Microsoft.JSInterop.JSException("no storage"));

    Render<SettingsKeeper>();

    Settings.Sound.Should().BeTrue();
    Settings.Vibration.Should().BeTrue();
  }

  [Fact]
  public void KeepTheChoiceForTheVisitWhenItCannotBeWritten()
  {
    Stored(null);
    JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new Microsoft.JSInterop.JSException("quota"));
    var cut = Render<SettingsKeeper>();

    cut.InvokeAsync(() => Settings.SetVibration(false));

    cut.WaitForAssertion(() => JSInterop.VerifyInvoke("localStorage.setItem"));
    Settings.Vibration.Should().BeFalse();
  }

  [Fact]
  public void ReadTheChoiceOncePerPage()
  {
    Stored(null);
    var cut = Render<SettingsKeeper>();

    cut.Render();

    JSInterop.Invocations.Count(i => i.Identifier == "localStorage.getItem").Should().Be(1);
  }

  [Fact]
  public void SitInTheLayoutOfEveryPage()
  {
    File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Hoss.Ui", "Layout", "MainLayout.razor"))
      .Should().Contain("<SettingsKeeper />", "the choice is read back on every page, before any table cue");
  }

  private static string RepositoryRoot()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Combine(dir.FullName, "Hoss.sln")))
        return dir.FullName;
    throw new InvalidOperationException("Hoss.sln not found above the test output.");
  }
}
