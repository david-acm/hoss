using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The table's sounds and vibrations reach hoss-feedback.js behind the Sound and Vibration switches. What each change
/// sounds like is TableCuesShould's; here: the defaults, the switches, and no burst on a catch-up.
/// </summary>
public sealed class SoundAndVibrationShould : UiTest
{
  private const int Ana = 1;
  private const string Module = "./_content/Hoss.Ui/hoss-feedback.js";

  private BunitJSModuleInterop Feedback()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("play", _ => true).SetVoidResult();
    return module;
  }

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private static void Push(IRenderedComponent<Game> cut, FakeHub hub) => cut.InvokeAsync(hub.PushGameChangedAsync);

  [Fact]
  public void StartWithSoundOffAndVibrationOn()
  {
    var settings = new GameSettings();

    settings.Sound.Should().BeFalse("audio is off until the player turns it on");
    settings.Vibration.Should().BeTrue();
  }

  [Fact]
  public void SendOnlyTheVibrationWhileSoundIsOff()
  {
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    Push(cut, Hub);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    var args = module.VerifyInvoke("play").Arguments;
    args[0].Should().BeEquivalentTo(Array.Empty<object>());
    args[1].Should().BeEquivalentTo(new[] { new { Pattern = "turn", At = 0 } });
  }

  [Fact]
  public void SendTheSoundOnceItIsOn()
  {
    Settings.SetSound(true);
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    Push(cut, Hub);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    var args = module.VerifyInvoke("play").Arguments;
    args[0].Should().BeEquivalentTo(new[] { new { Sound = "turn", At = 0 } });
    args[2].Should().Be("wood", "the theme picks the timbre");
  }

  [Fact]
  public void CallNothingWithBothSwitchesOff()
  {
    Settings.SetVibration(false);
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    Push(cut, Hub);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").ClassList.Should().Contain("your-move"));
    module.Invocations.Should().BeEmpty();
  }

  [Fact]
  public void PlayNothingWhenTheTableOpens()
  {
    Settings.SetSound(true);
    var module = Feedback();

    Open(AnasTurnToFollowSpades());

    module.Invocations.Should().BeEmpty();
  }

  [Fact]
  public void PlayOneMomentWhenAReconnectCatchesUpANewHand()
  {
    Settings.SetSound(true);
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 2 });

    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "9H", "10H", "JH", "QH", "KH", "AH") with
    {
      HandNumber = 10, Bids = [],
    };
    Push(cut, Hub);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    module.Invocations["play"].Should().ContainSingle("one change, one call");
    var sounds = ((IEnumerable<object>)module.Invocations["play"][0].Arguments[0]!).Select(t => t.GetType().GetProperty("Sound")!.GetValue(t));
    sounds.Should().OnlyContain(s => (string)s! == "deal" || (string)s! == "turn");
  }
}
