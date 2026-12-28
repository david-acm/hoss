using Hoss.Ui;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Hoss.UiTests;

/// <summary>
/// A cue on its way to hoss-feedback.js, without a table. The switches, and readying the audio for the first tap, are
/// SoundAndVibrationShould's, through the page.
/// </summary>
public sealed class CuePlayerShould : UiTest
{
  private const string Module = "./_content/Hoss.Ui/hoss-feedback.js";

  private static readonly TableCue YourMove = new(
    [new Tone(Sound.Turn, TimeSpan.FromMilliseconds(250))], [new Buzz(Pattern.Turn, TimeSpan.FromMilliseconds(250))]);

  private CuePlayer Player() => new(JSInterop.JSRuntime, Settings, Services.GetRequiredService<ThemeService>(), Flags);

  [Fact]
  public async Task SendTheSoundsAndTheTapsWithTheirTimesInOneCall()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("play", _ => true).SetVoidResult();

    await Player().PlayAsync(YourMove);

    var sent = module.VerifyInvoke("play").Arguments;
    sent[0].Should().BeEquivalentTo(new[] { new { Sound = "turn", At = 250 } });
    sent[1].Should().BeEquivalentTo(new[] { new { Pattern = "turn", At = 250 } });
    sent[2].Should().Be("wood");
  }

  [Fact]
  public async Task LoadTheScriptOnceForEveryCue()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("play", _ => true).SetVoidResult();
    module.SetupVoid("want", _ => true).SetVoidResult();
    var player = Player();

    await player.WantSoundAsync();
    await player.PlayAsync(YourMove);
    await player.PlayAsync(YourMove);

    module.Invocations["play"].Should().HaveCount(2);
    JSInterop.Invocations["import"].Should().ContainSingle();
  }

  [Fact]
  public async Task CarryOnWithoutABrowserToPlayIt()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("play", _ => true).SetException(new JSDisconnectedException("gone"));

    var play = () => Player().PlayAsync(YourMove);

    await play.Should().NotThrowAsync();
  }

  [Fact]
  public async Task LeaveTheBrowserAloneWhenItNeverPlayed()
  {
    await Player().DisposeAsync();

    JSInterop.Invocations.Should().BeEmpty();
  }
}
