using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The corner's one-tap mute (GameSettings.Mute / Unmute): silences the game's sounds and the music, and brings back
/// what was on before it. A switch flipped by hand since then is what counts.
/// </summary>
public sealed class GameSettingsMuteShould : UiTest
{
  [Fact]
  public void PlayTheMusicByDefault()
  {
    new Hoss.Ui.GameSettings().Music.Should().BeTrue("music is on until the player turns it off (owner's decision)");
  }

  [Fact]
  public void MarkTheStoredChoiceRecalledOnce()
  {
    var changes = 0;
    Settings.Changed += () => changes++;

    Settings.MarkRecalled();
    Settings.MarkRecalled();

    Settings.Recalled.Should().BeTrue();
    changes.Should().Be(1, "a second page's keeper changes nothing");
  }

  [Fact]
  public void SilenceTheSoundsAndTheMusicInOneChange()
  {
    Settings.SetMusic(true);
    var changes = 0;
    Settings.Changed += () => changes++;

    Settings.Mute();

    (Settings.Sound, Settings.Music).Should().Be((false, false));
    changes.Should().Be(1, "one write to the device, one re-render");
  }

  [Fact]
  public void BringBackWhatWasOnBeforeTheMute()
  {
    Settings.SetMusic(true);
    Settings.Mute();

    Settings.Unmute();

    (Settings.Sound, Settings.Music).Should().Be((true, true));
  }

  [Fact]
  public void BringBackOnlyTheSoundsWhenTheMusicWasOff()
  {
    Settings.SetMusic(false);
    Settings.Mute();

    Settings.Unmute();

    (Settings.Sound, Settings.Music).Should().Be((true, false));
  }

  [Fact]
  public void TurnTheSoundsOnWhenNothingWasMutedByTheButton()
  {
    // Sound switched off by hand (or remembered off from an earlier visit): the button brings the sounds back.
    Settings.SetMusic(false);
    Settings.SetSound(false);

    Settings.Unmute();

    (Settings.Sound, Settings.Music).Should().Be((true, false));
  }

  [Fact]
  public void ForgetWhatWasOnOnceASwitchIsFlippedByHand()
  {
    Settings.SetMusic(true);
    Settings.Mute();
    Settings.SetMusic(false);   // the player switched the music off in the sheet while muted

    Settings.Unmute();

    (Settings.Sound, Settings.Music).Should().Be((true, false));
  }
}
