using Hoss.Ui.Components;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Components;

/// <summary>
/// The settings sheet the gear opens on every screen (Layout/CornerBar): every switch and the theme, in one place, out of
/// the game info sheet. It is a dialog with its own close button, and the scrim or Escape closes it too.
/// </summary>
public sealed class SettingsSheetShould : UiTest
{
  private int _closed;

  private IRenderedComponent<SettingsSheet> Sheet(bool open = true) => Render<SettingsSheet>(p => p
    .Add(s => s.Open, open)
    .Add(s => s.OnClose, () => _closed++));

  [Fact]
  public void StayOutOfTheWayWhileClosed()
  {
    Sheet(open: false).Markup.Trim().Should().BeEmpty();
  }

  [Fact]
  public void OpenAsADialogNamedSettings()
  {
    var sheet = Sheet().Find("[data-testid=settings-sheet]");

    sheet.GetAttribute("role").Should().Be("dialog");
    sheet.GetAttribute("aria-modal").Should().Be("true");
    TextOf(sheet.QuerySelector("#" + sheet.GetAttribute("aria-labelledby"))!).Should().Be("SETTINGS");
  }

  [Fact]
  public void HoldEverySwitchAndTheThemeInOrder()
  {
    Sheet().FindAll("[role=switch], [role=radiogroup]").Select(e => e.GetAttribute("data-testid")).Should()
      .Equal("switch-sound", "switch-vibration", "switch-music", "switch-guided", "switch-reactions", "switch-theme");
  }

  [Fact]
  public void HideSupportWhenTipJarIsOff()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = false });

    Sheet().FindAll("[data-testid=support-hoss]").Should().BeEmpty();
  }

  [Fact]
  public void OfferSupportWhenTipJarIsOn()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });

    Sheet().FindAll("[data-testid=support-hoss]").Should().ContainSingle();
  }

  [Fact]
  public void ReportTheSupportSheetOpenedFromTheSettings()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });

    Sheet().Find("[data-testid=support-hoss]").Click();

    Api.Usage.Should().Equal(("TipSheetOpened", null));
  }

  [Fact]
  public void TakeTheFocusBackWhenTheSupportSheetCloses()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    var cut = Sheet();
    cut.Find("[data-testid=support-hoss]").Click();
    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2);   // the settings as they opened, then the support sheet

    cut.Find("[data-testid=close-support]").Click();

    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 3);
    cut.Find("[data-testid=settings-sheet]").KeyDown(new KeyboardEventArgs { Key = "Escape" });
    _closed.Should().Be(1, "Escape reaches the settings again");
  }

  [Fact]
  public void SwitchSoundOffFromOn()
  {
    var cut = Sheet();
    cut.Find("[data-testid=switch-sound]").GetAttribute("aria-checked").Should().Be("true", "sound is on until the player turns it off");

    cut.Find("[data-testid=switch-sound]").Click();

    Settings.Sound.Should().BeFalse();
    cut.Find("[data-testid=switch-sound]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public void SwitchVibrationOffNextToSound()
  {
    var cut = Sheet();
    var vibration = cut.Find("[data-testid=switch-vibration]");
    vibration.GetAttribute("aria-checked").Should().Be("true");
    vibration.PreviousElementSibling!.GetAttribute("data-testid").Should().Be("switch-sound");

    vibration.Click();

    Settings.Vibration.Should().BeFalse();
    Settings.Sound.Should().BeTrue("sound is its own switch");
    cut.Find("[data-testid=switch-vibration]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public void SwitchMusicOffFromOnNextToVibration()
  {
    var cut = Sheet();
    var music = cut.Find("[data-testid=switch-music]");
    music.GetAttribute("aria-checked").Should().Be("true", "music is on until the player turns it off");
    music.PreviousElementSibling!.GetAttribute("data-testid").Should().Be("switch-vibration");

    music.Click();

    Settings.Music.Should().BeFalse();
    Settings.Sound.Should().BeTrue("music is its own switch");
    cut.Find("[data-testid=switch-music]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public void SwitchGuidedModeOnAndOff()
  {
    var cut = Sheet();

    cut.Find("[data-testid=switch-guided]").Click();

    Settings.Guided.Should().BeTrue();
    cut.Find("[data-testid=switch-guided]").GetAttribute("aria-checked").Should().Be("true");
  }

  [Fact]
  public void KeepVibrationOffWhenTheSheetOpensAgain()
  {
    Sheet().Find("[data-testid=switch-vibration]").Click();

    Sheet().Find("[data-testid=switch-vibration]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public void ShowASwitchFlippedElsewhereAtOnce()
  {
    var cut = Sheet();

    Settings.SetSound(false);   // the corner's sound button, say

    cut.WaitForAssertion(() => cut.Find("[data-testid=switch-sound]").GetAttribute("aria-checked").Should().Be("false"));
  }

  [Fact]
  public void SwitchTheTheme()
  {
    var cut = Sheet();
    cut.Find("[data-testid=theme-wood]").GetAttribute("aria-checked").Should().Be("true");

    cut.Find("[data-testid=theme-neon]").Click();

    Services.GetRequiredService<ThemeService>().Current.Should().BeSameAs(HossThemes.Neon);
    cut.Find("[data-testid=theme-neon]").GetAttribute("aria-checked").Should().Be("true");
  }

  [Fact]
  public void CloseFromTheButtonTheScrimOrEscape()
  {
    var cut = Sheet();
    cut.Find("[data-testid=close-settings]").GetAttribute("aria-label").Should().Be("Close settings");

    cut.Find("[data-testid=close-settings]").Click();
    cut.Find("[data-testid=settings-scrim]").Click();
    cut.Find("[data-testid=settings-sheet]").KeyDown(new KeyboardEventArgs { Key = "Escape" });

    _closed.Should().Be(3);
  }

  [Fact]
  public void LeaveTheGameToTheInfoSheet()
  {
    var cut = Sheet();

    cut.FindAll("[data-testid=sheet-score], [data-testid=how-hoss-works], [data-testid=whats-new-row]").Should().BeEmpty();
  }

  /// <summary>The gear keeps the focus when clicked: the sheet takes it once open (so Escape reaches it), once only.</summary>
  [Fact]
  public void TakeTheFocusOnceWhenItOpens()
  {
    var cut = Sheet();
    cut.Render();

    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 1);
    cut.Render(p => p.Add(s => s.Open, false));
    cut.Render(p => p.Add(s => s.Open, true));
    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2);
  }
}
