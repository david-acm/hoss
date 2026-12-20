using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Theme;
using Microsoft.Extensions.DependencyInjection;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The table's sounds and vibrations reach hoss-feedback.js behind the Sound and Vibration switches. What each change
/// sounds like is TableCuesShould's; here: the defaults (both on), the switches, readying the audio for the first tap,
/// and no burst on a catch-up.
/// </summary>
public sealed class SoundAndVibrationShould : UiTest
{
  private const int Ana = 1;
  private const string Module = "./_content/Hoss.Ui/hoss-feedback.js";

  private BunitJSModuleInterop Feedback()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("play", _ => true).SetVoidResult();
    module.SetupVoid("want", _ => true).SetVoidResult();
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
  public void StartWithSoundAndVibrationOn()
  {
    var settings = new GameSettings();

    settings.Sound.Should().BeTrue("sound is on until the player turns it off (an iPhone's silent switch mutes it)");
    settings.Vibration.Should().BeTrue();
  }

  [Fact]
  public void KeepSoundOffOnceThePlayerTurnedItOff()
  {
    var settings = new GameSettings();

    settings.SetSound(false);
    settings.SetVibration(true);
    settings.SetGuided(true);

    settings.Sound.Should().BeFalse("a choice the player made stays made: only the starting value changed");
  }

  [Fact]
  public void SendOnlyTheVibrationWhileSoundIsOff()
  {
    Settings.SetSound(false);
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
  public void SendTheSoundWithoutThePlayerTurningItOn()
  {
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    Push(cut, Hub);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    var args = module.VerifyInvoke("play").Arguments;
    args[0].Should().BeEquivalentTo(new[] { new { Sound = "turn", At = 0 } });
    args[2].Should().Be("wood", "the theme picks the cue set");
  }

  [Fact]
  public void SendTheThemeOnScreenWithEachCueSoAThemeChangeIsHeardAtOnce()
  {
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });
    var themes = Services.GetRequiredService<ThemeService>();

    cut.InvokeAsync(() => themes.Select("neon"));
    Api.Game = AnasTurnToFollowSpades();
    Push(cut, Hub);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    module.VerifyInvoke("play").Arguments[2].Should().Be("neon", "the next cue after the change plays neon's set");
  }

  [Fact]
  public void CallNothingWithBothSwitchesOff()
  {
    Settings.SetSound(false);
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
    var module = Feedback();

    Open(AnasTurnToFollowSpades());

    module.Invocations.Should().NotContain(i => i.Identifier == "play");
  }

  [Fact]
  public void ReadyTheAudioForThePlayersFirstTapWhenTheTableOpens()
  {
    // Browsers start audio only in a tap: told sound is wanted, hoss-feedback.js starts it on the first one, so the
    // first sound after it plays instead of being dropped.
    var module = Feedback();

    var cut = Open(AnasTurnToFollowSpades());

    cut.WaitForAssertion(() => module.VerifyInvoke("want").Arguments.Should().Equal(true));
  }

  [Fact]
  public void KeepTheTableAndAskAgainWhenTheAudioCannotBeReadied()
  {
    var module = JSInterop.SetupModule(Module);
    module.SetupVoid("play", _ => true).SetVoidResult();
    module.SetupVoid("want", _ => true).SetException(new Microsoft.JSInterop.JSException("no audio here"));
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });
    cut.WaitForAssertion(() => module.VerifyInvoke("want"));

    Api.Game = AnasTurnToFollowSpades();
    Push(cut, Hub);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").ClassList.Should().Contain("your-move"));
    cut.WaitForAssertion(() => module.Invocations["want"].Count.Should().BeGreaterThan(1, "it was never told, so it is told on the next render"));
  }

  [Fact]
  public void LeaveTheAudioAloneWhileSoundIsOff()
  {
    Settings.SetSound(false);
    var module = Feedback();

    Open(AnasTurnToFollowSpades());

    module.Invocations.Should().NotContain(i => i.Identifier == "want");
  }

  [Fact]
  public void StopWantingTheAudioWhenThePlayerTurnsSoundOff()
  {
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades());
    cut.WaitForAssertion(() => module.VerifyInvoke("want"));

    cut.InvokeAsync(() => Settings.SetSound(false));

    cut.WaitForAssertion(() => module.Invocations["want"].Select(i => i.Arguments[0]).Should().Equal(true, false));
  }

  [Fact]
  public void PlayOneMomentWhenAReconnectCatchesUpANewHand()
  {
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
