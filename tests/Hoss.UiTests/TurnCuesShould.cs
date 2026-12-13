using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// What tells a player it is their move (the banner above the hand, the cue) or whom the table waits for (the
/// waiting line and that seat's ring), the card winning the trick, and Guided mode's "partner has it" hint.
/// </summary>
public sealed class TurnCuesShould : UiTest
{
  private const int Ana = 1;
  private const string CueModule = "./_content/Hoss.Ui/hoss-turn-cue.js";

  /// <summary>Hearts trump: Cy led K♠, Dee played 9♠; Ana must follow spades, and only her A♠ beats Cy.</summary>
  private static GameResponse PartnerWinning() =>
    Playing(["AS", "10S", "JH", "KC"], current: 0, leader: 2, plays: [(2, "KS"), (3, "9S")]);

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  [Fact]
  public void SayWhoTheTableWaitsForAndRingTheirSeat()
  {
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 3 });

    cut.Find("[data-testid=status]").TextContent.Should().Be("Waiting for Dee to play");
    cut.Find("[data-testid=seat-badge-3]").ClassList.Should().Contain("turn");
    cut.FindAll(".seat-badge.turn").Should().ContainSingle();
    cut.Find("[data-testid=my-badge]").ClassList.Should().NotContain("turn");
  }

  [Fact]
  public void MarkTheBannerAsYourMove()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=status]").ClassList.Should().Contain("your-move");
    cut.Find("[data-testid=hand]").ClassList.Should().Contain("active");
  }

  [Fact]
  public void KeepTheWaitingLineQuiet()
  {
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    cut.Find("[data-testid=status]").ClassList.Should().NotContain("your-move");
    cut.Find("[data-testid=hand]").ClassList.Should().NotContain("active");
  }

  [Fact]
  public void SayYourTeamIsWinningWhenYourPartnerHasTheTrick()
  {
    var cut = Open(PartnerWinning());

    TextOf(cut.Find("[data-testid=status-detail]")).Should().Be("Your team is winning this trick");
    cut.Find("[data-testid=trick-top] [data-testid=card-KS]").ClassList.Should().Contain("win-us");
  }

  [Fact]
  public void CrownTheOpponentsWinningCardInTheirColour()
  {
    var cut = Open(AnasTurnToFollowSpades());

    var winning = cut.Find("[data-testid=trick-right] [data-testid=card-AS]");
    winning.ClassList.Should().Contain("win-them");
    winning.QuerySelector("[data-testid=crown]").Should().NotBeNull();
  }

  [Fact]
  public void HintTheCardsThatWouldBeatYourPartnerInGuidedMode()
  {
    Settings.SetGuided(true);

    var cut = Open(PartnerWinning());

    cut.FindAll("[data-testid=hand] [data-testid=card-note]").Should().ContainSingle()
      .Which.TextContent.Should().Be("PARTNER HAS IT");
    cut.Find("[data-testid=hand] [data-testid=card-AS] [data-testid=card-note]").Should().NotBeNull();
    cut.Find("[data-testid=hand] [data-testid=card-AS]").GetAttribute("data-state").Should().Be("normal", "it stays playable");
  }

  [Fact]
  public void GiveNoPartnerHintInStandardMode()
  {
    var cut = Open(PartnerWinning());

    cut.FindAll("[data-testid=card-note]").Should().BeEmpty();
  }

  [Fact]
  public void CueYourMoveWithSoundWhenItArrives()
  {
    var module = JSInterop.SetupModule(CueModule);
    module.SetupVoid("cue", _ => true).SetVoidResult();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => module.VerifyInvoke("cue").Arguments.Should().Equal(true, true));
  }

  [Fact]
  public void CueYourMoveWithoutSoundWhenSoundIsOff()
  {
    Settings.SetSound(false);
    var module = JSInterop.SetupModule(CueModule);
    module.SetupVoid("cue", _ => true).SetVoidResult();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => module.VerifyInvoke("cue").Arguments.Should().Equal(false, true));
  }

  [Fact]
  public void CueYourMoveWithoutVibrationWhenVibrationIsOff()
  {
    Settings.SetVibration(false);
    var module = JSInterop.SetupModule(CueModule);
    module.SetupVoid("cue", _ => true).SetVoidResult();
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    Api.Game = AnasTurnToFollowSpades();
    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => module.VerifyInvoke("cue").Arguments.Should().Equal(true, false));
  }

  [Fact]
  public void GiveNoCueWhenTheTableOpensOnYourMove()
  {
    var module = JSInterop.SetupModule(CueModule);
    module.SetupVoid("cue", _ => true).SetVoidResult();

    Open(AnasTurnToFollowSpades());

    module.Invocations.Should().BeEmpty();
  }

  [Fact]
  public void ShowTheSecondLineUnderTheStatus()
  {
    var cut = Render<StatusLine>(p => p.Add(s => s.Text, "PICK A CARD TO PLAY").Add(s => s.Detail, "Dee is winning with A♠︎").Add(s => s.Turn, true));

    TextOf(cut.Find("[data-testid=status-detail]")).Should().Be("Dee is winning with A♠︎");
    cut.Find("[data-testid=status]").ClassList.Should().Contain("your-move");
  }

  [Fact]
  public void LeaveOutAnEmptySecondLine()
  {
    var cut = Render<StatusLine>(p => p.Add(s => s.Text, "Waiting for Dee to bid"));

    cut.FindAll("[data-testid=status-detail]").Should().BeEmpty();
  }

  [Fact]
  public void SayThePartnerHintToScreenReaders()
  {
    var cut = Render<PlayingCard>(p => p.Add(c => c.Card, Card.Parse("AS")).Add(c => c.Note, "PARTNER HAS IT").Add(c => c.OnClick, (Card _) => { }));

    cut.Find("[data-testid=card-AS]").GetAttribute("aria-label").Should().Be("Ace of spades, playable, partner has it");
  }
}
