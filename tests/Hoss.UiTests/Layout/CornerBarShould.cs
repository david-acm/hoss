using Hoss.Features.GetFeatures;
using Hoss.Ui.Layout;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The top-right corner of every screen (MainLayout): Sound, Settings and Send feedback, in one bar. Sound mutes
/// everything (game sounds and music) or brings back what was on in one tap and shows which; the gear opens the
/// settings sheet.
/// </summary>
public sealed class CornerBarShould : UiTest
{
  public CornerBarShould() =>
    JSInterop.SetupModule("./_content/Hoss.Ui/Layout/FeedbackButton.razor.js");

  [Fact]
  public void HoldSoundSettingsAndFeedbackInThatOrder()
  {
    var cut = Render<CornerBar>();

    cut.Find("[data-testid=corner-bar]").Children.Select(c => c.GetAttribute("data-testid")).Should()
      .Equal("sound-button", "settings-button", "feedback-button");
  }

  [Fact]
  public void NameTheSoundButtonAndShowItIsOn()
  {
    var sound = Render<CornerBar>().Find("[data-testid=sound-button]");

    sound.GetAttribute("aria-label").Should().Be("Sound");
    sound.GetAttribute("aria-pressed").Should().Be("true", "sound is on until the player turns it off");
    sound.QuerySelector("[data-testid=sound-on-icon]").Should().NotBeNull();
  }

  [Fact]
  public void MuteInOneTapAndShowIt()
  {
    var cut = Render<CornerBar>();

    cut.Find("[data-testid=sound-button]").Click();

    Settings.Sound.Should().BeFalse();
    var sound = cut.Find("[data-testid=sound-button]");
    sound.GetAttribute("aria-pressed").Should().Be("false");
    sound.QuerySelector("[data-testid=sound-off-icon]").Should().NotBeNull();
    sound.QuerySelector("[data-testid=sound-on-icon]").Should().BeNull();
  }

  [Fact]
  public void UnmuteInOneTap()
  {
    Settings.SetMusic(false);
    Settings.SetSound(false);
    var cut = Render<CornerBar>();

    cut.Find("[data-testid=sound-button]").Click();

    Settings.Sound.Should().BeTrue();
    cut.Find("[data-testid=sound-button]").GetAttribute("aria-pressed").Should().Be("true");
  }

  [Fact]
  public void FollowTheSoundSwitchInTheSettingsSheet()
  {
    Settings.SetMusic(false);   // else the music is still audible
    var cut = Render<CornerBar>();
    cut.Find("[data-testid=settings-button]").Click();

    cut.Find("[data-testid=switch-sound]").Click();

    cut.Find("[data-testid=sound-button]").GetAttribute("aria-pressed").Should().Be("false");
  }

  [Fact]
  public void MuteTheMusicToo()
  {
    Settings.SetMusic(true);
    var cut = Render<CornerBar>();

    cut.Find("[data-testid=sound-button]").Click();

    Settings.Sound.Should().BeFalse();
    Settings.Music.Should().BeFalse("one tap silences everything (owner's decision)");
    Settings.Vibration.Should().BeTrue("vibration is no sound: its own switch");
    cut.Find("[data-testid=sound-button]").GetAttribute("aria-pressed").Should().Be("false");
  }

  [Fact]
  public void BringTheMusicBackOnTheNextTapWhenItWasOn()
  {
    Settings.SetMusic(true);
    var cut = Render<CornerBar>();

    cut.Find("[data-testid=sound-button]").Click();
    cut.Find("[data-testid=sound-button]").Click();

    Settings.Sound.Should().BeTrue();
    Settings.Music.Should().BeTrue("it was on before the mute");
  }

  [Fact]
  public void LeaveTheMusicOffOnTheNextTapWhenItWasOff()
  {
    Settings.SetMusic(false);
    var cut = Render<CornerBar>();

    cut.Find("[data-testid=sound-button]").Click();
    cut.Find("[data-testid=sound-button]").Click();

    Settings.Sound.Should().BeTrue();
    Settings.Music.Should().BeFalse("it was off before the mute");
  }

  [Fact]
  public void ShowUnmutedWhileOnlyTheMusicPlays()
  {
    Settings.SetSound(false);
    Settings.SetMusic(true);

    var sound = Render<CornerBar>().Find("[data-testid=sound-button]");

    sound.GetAttribute("aria-pressed").Should().Be("true", "something is audible: the music");
    sound.QuerySelector("[data-testid=sound-on-icon]").Should().NotBeNull();
  }

  [Fact]
  public void SilenceTheMusicWhenOnlyTheMusicPlays()
  {
    Settings.SetSound(false);
    Settings.SetMusic(true);
    var cut = Render<CornerBar>();

    cut.Find("[data-testid=sound-button]").Click();

    Settings.Music.Should().BeFalse();
    cut.Find("[data-testid=sound-button]").GetAttribute("aria-pressed").Should().Be("false");
  }

  [Fact]
  public void ShowMutedWhenTheMusicIsOnButItsFlagIsOff()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.Music] = false });
    Settings.SetSound(false);
    Settings.SetMusic(true);

    var sound = Render<CornerBar>().Find("[data-testid=sound-button]");

    sound.GetAttribute("aria-pressed").Should().Be("false", "nothing plays: no sound, and no music without its flag");
  }

  [Fact]
  public void FollowTheMusicSwitchInTheSettingsSheet()
  {
    Settings.SetMusic(false);
    Settings.SetSound(false);
    var cut = Render<CornerBar>();
    cut.Find("[data-testid=sound-button]").GetAttribute("aria-pressed").Should().Be("false");
    cut.Find("[data-testid=settings-button]").Click();

    cut.Find("[data-testid=switch-music]").Click();

    cut.Find("[data-testid=sound-button]").GetAttribute("aria-pressed").Should().Be("true");
  }

  [Fact]
  public void OpenTheSettingsSheetFromTheGear()
  {
    var cut = Render<CornerBar>();
    var gear = cut.Find("[data-testid=settings-button]");
    gear.GetAttribute("aria-label").Should().Be("Settings");
    gear.GetAttribute("aria-haspopup").Should().Be("dialog");
    gear.GetAttribute("aria-expanded").Should().Be("false");
    cut.FindAll("[data-testid=settings-sheet]").Should().BeEmpty();

    gear.Click();

    cut.Find("[data-testid=settings-sheet]").Should().NotBeNull();
    cut.Find("[data-testid=settings-button]").GetAttribute("aria-expanded").Should().Be("true");
  }

  [Fact]
  public void CloseTheSettingsSheet()
  {
    var cut = Render<CornerBar>();
    cut.Find("[data-testid=settings-button]").Click();

    cut.Find("[data-testid=close-settings]").Click();

    cut.FindAll("[data-testid=settings-sheet]").Should().BeEmpty();
    cut.Find("[data-testid=settings-button]").GetAttribute("aria-expanded").Should().Be("false");
  }

  [Fact]
  public void KeepEveryButtonAFortyFourPixelTarget()
  {
    // Each round button's CSS: 44px square (CornerBar's and FeedbackButton's own), so a thumb finds it on a phone.
    foreach (var (file, selector) in new[] { ("CornerBar.razor.css", ".corner-button {"), ("FeedbackButton.razor.css", ".feedback-open {") })
    {
      var css = File.ReadAllText(Path.Combine(Repository.Root(), "src", "Hoss.Ui", "Layout", file));
      var rule = css[css.IndexOf(selector, StringComparison.Ordinal)..];
      rule = rule[..rule.IndexOf('}')];
      rule.Should().Contain("width: 44px;").And.Contain("height: 44px;", $"{file} keeps a 44px target");
    }
  }

  [Fact]
  public void ShowOnceAroundAnyPage()
  {
    JSInterop.Setup<string?>("localStorage.getItem", "hoss-theme").SetResult("wood");

    var cut = Render<MainLayout>(p => p.Add(l => l.Body, b => b.AddMarkupContent(0, "<p id=\"page\">lobby</p>")));

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=corner-bar]").Should().ContainSingle());
    cut.FindAll("[data-testid=sound-button]").Should().ContainSingle();
    cut.FindAll("[data-testid=settings-button]").Should().ContainSingle();
    cut.FindAll("[data-testid=feedback-button]").Should().ContainSingle();
  }

  [Fact]
  public void SitInTheLayoutOfEveryPage()
  {
    var layout = File.ReadAllText(Path.Combine(Repository.Root(), "src", "Hoss.Ui", "Layout", "MainLayout.razor"));

    layout.Should().Contain("<CornerBar />", "landing, lobby and table all carry the same corner");
    layout.Should().NotContain("<FeedbackButton />", "the feedback button is the corner bar's, not a second one");
  }

  /// <summary>The sheet takes the focus when it opens, and closing it moves the focus on again (to the gear).</summary>
  [Fact]
  public void MoveTheFocusBackOutOfTheSettingsSheetWhenItCloses()
  {
    var cut = Render<CornerBar>();
    cut.Find("[data-testid=settings-button]").Click();
    JSInterop.VerifyFocusAsyncInvoke(calledTimes: 1);

    cut.Find("[data-testid=settings-sheet]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=settings-sheet]").Should().BeEmpty();
    var moves = JSInterop.VerifyFocusAsyncInvoke(calledTimes: 2);
    moves[1].Arguments[0].Should().NotBe(moves[0].Arguments[0], "the focus leaves the closed sheet");
  }
}
