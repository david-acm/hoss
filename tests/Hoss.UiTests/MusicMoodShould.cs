using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The table's thrilling moments reach the music and the heartbeat (issue 372): Game.razor sends each change's mood
/// shifts with its cue to hoss-feedback.js, which muffles the music (hoss-music.js) and beats the heartbeat. Each shift
/// says whether its heartbeat sounds (Sound) and vibrates (Vibration); none is sent with Music, Sound and Vibration all
/// off, and the table calms the music as it closes. What shifts when is TableCuesShould's and ThrillShould's.
/// </summary>
public sealed class MusicMoodShould : UiTest
{
  private const int Ana = 1;

  private BunitJSModuleInterop Feedback()
  {
    var module = JSInterop.SetupModule("./_content/Hoss.Ui/hoss-feedback.js");
    module.SetupVoid("play", _ => true).SetVoidResult();
    module.SetupVoid("want", _ => true).SetVoidResult();
    module.SetupVoid("settle", _ => true).SetVoidResult();
    return module;
  }

  private static GameResponse BensTurnToBid() => Dealt(GameStage.Bidding, dealer: 3, current: 1, "9H", "10H", "JH", "QH", "KH", "AH");

  /// <summary>Ben calls Hoss; Dee, the dealer, may overcall it.</summary>
  private static GameResponse BenCallsHoss() => BensTurnToBid() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Hoss)] };

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private async Task CallHossAsync(IRenderedComponent<Game> cut)
  {
    Api.Game = BenCallsHoss();
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  [Fact]
  public async Task SendTheMoodShiftWithTheCueAndWhetherItsHeartbeatSoundsAndVibrates()
  {
    var module = Feedback();
    var cut = Open(BensTurnToBid());

    await CallHossAsync(cut);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    var args = module.VerifyInvoke("play").Arguments;
    args.Should().HaveCount(4);
    args[3].Should().BeEquivalentTo(new[] { new { Mood = "hoss", At = 0, Sound = true, Vibration = true } });
  }

  [Fact]
  public async Task SendTheShiftWithMusicOffSoTheHeartbeatStillBeats()
  {
    Settings.SetMusic(false);
    Settings.SetSound(false);
    var module = Feedback();
    var cut = Open(BensTurnToBid());

    await CallHossAsync(cut);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    var args = module.VerifyInvoke("play").Arguments;
    args[0].Should().BeEquivalentTo(Array.Empty<object>(), "Sound is off");
    args[3].Should().BeEquivalentTo(new[] { new { Mood = "hoss", At = 0, Sound = false, Vibration = true } },
      "the heartbeat still vibrates; there is no music to muffle");
  }

  [Fact]
  public async Task ShiftTheMusicWithSoundAndVibrationOff()
  {
    Settings.SetSound(false);
    Settings.SetVibration(false);
    var module = Feedback();
    var cut = Open(BensTurnToBid());

    await CallHossAsync(cut);

    cut.WaitForAssertion(() => module.VerifyInvoke("play"));
    var args = module.VerifyInvoke("play").Arguments;
    args[1].Should().BeEquivalentTo(Array.Empty<object>(), "Vibration is off");
    args[3].Should().BeEquivalentTo(new[] { new { Mood = "hoss", At = 0, Sound = false, Vibration = false } },
      "the music muffles on its own switch, with no heartbeat");
  }

  [Fact]
  public async Task SendNothingWithMusicSoundAndVibrationAllOff()
  {
    Settings.SetMusic(false);
    Settings.SetSound(false);
    Settings.SetVibration(false);
    var module = Feedback();
    var cut = Open(BensTurnToBid());

    await CallHossAsync(cut);

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    module.Invocations.Should().NotContain(i => i.Identifier == "play");
  }

  [Fact]
  public async Task CalmTheMusicAsTheTableCloses()
  {
    var module = Feedback();
    var cut = Open(BensTurnToBid());
    await CallHossAsync(cut);
    cut.WaitForAssertion(() => module.VerifyInvoke("play"));

    await DisposeComponentsAsync();

    module.VerifyInvoke("settle").Arguments.Should().Equal("calm");
  }

  [Fact]
  public async Task LeaveTheMusicAloneAsATableThatNeverShiftedItCloses()
  {
    var module = Feedback();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });
    Api.Game = AnasTurnToFollowSpades();
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => module.VerifyInvoke("play"));

    await DisposeComponentsAsync();

    module.Invocations.Should().NotContain(i => i.Identifier == "settle");
  }
}
