using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Components;

/// <summary>
/// The iOS app's haptics check, under the Vibration switch in the settings sheet: the owner felt nothing in a whole
/// TestFlight game, and a phone's log needs a Mac to read. The host says what its haptics did (<see cref="HapticsCheck"/>):
/// how many patterns it handed iOS this visit, or that Low Power Mode or a device without a motor plays none; TEST plays
/// your-turn's pattern at once. On the web the browser vibrates and there is nothing to check.
/// </summary>
public sealed class HapticsCheckShould : UiTest
{
  private readonly List<string> _played = [];

  private void InTheApp(HapticsCheck check) => Services.AddSingleton(new Haptics(pattern =>
  {
    _played.Add(pattern);
    return Task.CompletedTask;
  }, () => check));

  private IRenderedComponent<SettingsSheet> Sheet() => Render<SettingsSheet>(p => p.Add(s => s.Open, true));

  [Fact]
  public void Show_no_check_on_the_web()
  {
    Sheet().FindAll("[data-testid=haptics-check]").Should().BeEmpty("the browser vibrates by itself");
  }

  [Fact]
  public void Say_how_many_vibrations_reached_the_phone_and_where_to_look_when_none_was_felt()
  {
    InTheApp(new HapticsCheck(Played: 12, LowPowerMode: false, CanVibrate: true));

    TextOf(Sheet().Find("[data-testid=haptics-check]")).Should()
      .Contain("12 vibrations sent to the iPhone so far").And.Contain("Sounds & Haptics");
  }

  [Fact]
  public void Say_that_low_power_mode_plays_no_vibration()
  {
    InTheApp(new HapticsCheck(Played: 3, LowPowerMode: true, CanVibrate: true));

    TextOf(Sheet().Find("[data-testid=haptics-check]")).Should().Contain("Low Power Mode is on");
  }

  [Fact]
  public void Say_when_the_device_cannot_vibrate()
  {
    InTheApp(new HapticsCheck(Played: 0, LowPowerMode: false, CanVibrate: false));

    TextOf(Sheet().Find("[data-testid=haptics-check]")).Should().Contain("can't vibrate");
  }

  [Fact]
  public void Play_your_turns_pattern_when_tested()
  {
    InTheApp(new HapticsCheck(Played: 0, LowPowerMode: false, CanVibrate: true));

    Sheet().Find("[data-testid=haptics-test]").Click();

    _played.Should().Equal("turn");
  }

  [Fact]
  public void Read_the_check_again_after_a_test()
  {
    var played = 0;
    Services.AddSingleton(new Haptics(_ =>
    {
      played++;
      return Task.CompletedTask;
    }, () => new HapticsCheck(played, LowPowerMode: false, CanVibrate: true)));
    var cut = Sheet();

    cut.Find("[data-testid=haptics-test]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=haptics-check]")).Should().Contain("1 vibration sent"));
  }
}
