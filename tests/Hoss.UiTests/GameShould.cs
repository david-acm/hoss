using Hoss.Domain;
using Hoss.Features.DealHand;
using Hoss.Features.GetGame;
using Hoss.Features.PlayCard;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

public sealed class GameShould : UiTest
{
  private const int Ana = 1;

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private string PlayCardPath => $"/api/games/{Code}/players/{Ana}/cards";

  [Fact]
  public void ReadTheGameAsThisPlayerAndListenForChanges()
  {
    Open(AnasTurnToFollowSpades());

    Api.Requests.Should().Contain(r => r.PathAndQuery == $"/api/games/{Code}?playerId={Ana}");
    Hub.Connections.Should().Equal(Code);
  }

  [Fact]
  public void SendPlayersBackToTheLobbyBeforeTheGameStarts()
  {
    Api.Game = Game(Code, Player(1, "Ana", 0));
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");

    Render<Game>(p => p.Add(g => g.GameId, Code));

    Navigation.Uri.Should().EndWith($"/games/{Code}?playerId=1");
  }

  [Fact]
  public void ShowTheScoreUsFirstAndTheOtherThreeSeats()
  {
    var cut = Open(AnasTurnToFollowSpades());

    (cut.Find("[data-testid=score-us]").TextContent, cut.Find("[data-testid=score-them]").TextContent).Should().Be(("18", "24"));
    cut.FindAll("[data-testid^=seat-badge-]").Select(b => TextOf(b)).Should().Equal("Ben", "Cy", "Dee");
    cut.Find("[data-testid=my-badge]").ClassList.Should().Contain("turn");
  }

  [Fact]
  public void LetTheDealerDeal()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 0));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/hands", new DealHandResponse(Code, 1, 0, 1));
    Api.Game = Dealt(GameStage.Bidding, dealer: 0, current: 1, "JH", "KS");

    Clock.Advance(TimeSpan.FromSeconds(5));   // the pairing reveal plays first; the deal button follows it (#337)
    cut.WaitForAssertion(() => cut.Find("[data-testid=deal]"));
    cut.Find("[data-testid=deal]").Click();
    // The deal's answer and re-read arrive on their own time; the bidding's wait for the cards to land starts only then,
    // so the clock moves once the dealt hand is on the table (#377), never before.
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Bidding"));
    Clock.Advance(TimeSpan.FromSeconds(5));   // the bidding comes in once the dealt cards have landed (#352)

    cut.WaitForAssertion(() => cut.Find("[data-testid=bidding]"));
    Api.BodyOf<DealHand>(HttpMethod.Post, $"/api/games/{Code}/hands").Should().Be(new DealHand(new PlayerId(Ana)));
    cut.FindAll("[data-testid=hand] [data-testid^=card-]").Should().HaveCount(2, "the hand shows while bidding");
  }

  [Fact]
  public void ShowADealMadeWhileThePageWasStillJoiningTheLiveUpdates()
  {
    // The page reads the table, then joins the hub; a deal committed in between is never pushed to it.
    Hub.WhileJoining = () => Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS");

    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));

    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Bidding"));
  }

  [Fact]
  public void ShowEveryoneElseWhoIsDealing()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));

    cut.FindAll("[data-testid=deal]").Should().BeEmpty();
    cut.Find("[data-testid=status]").TextContent.Should().Be("Waiting for Dee to deal");
  }

  [Fact]
  public void LayOutTheTrickWithTrumpAndTheSuitAsked()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=trump-mark]").GetAttribute("aria-label").Should().Be("Hearts is trump");
    cut.Find("[data-testid=trick-left]").TextContent.Should().Contain("LED");
    cut.Find("[data-testid=trick-left] [data-testid=card-QS]").Should().NotBeNull();
    cut.Find("[data-testid=trick-right] [data-testid=card-tag]").TextContent.Should().Be("WINNING");
    cut.Find("[data-testid=need]").TextContent.Should().Be("NEED 4");
    cut.Find("[data-testid=status]").TextContent.Should().Be("PICK A CARD TO PLAY");
    TextOf(cut.Find("[data-testid=status-detail]")).Should().Be("Dee is winning with A♠︎");
  }

  [Fact]
  public void DrawTheSuitOnThePlayButtonInTheBodyFace()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=card-KS]").Click();

    cut.Find("[data-testid=play] .suit-glyph").TextContent.Should().Be("♠︎");
  }

  [Fact]
  public void PlayTheSelectedCardWithThePlayButton()
  {
    var cut = Open(AnasTurnToFollowSpades());
    cut.Find("[data-testid=play]").HasAttribute("disabled").Should().BeTrue();
    Api.Reply(HttpMethod.Post, PlayCardPath, new PlayCardResponse(Code, Ana, Card.Parse("KS"), GameStage.Playing, 1, 3, null, 18, 24, null));

    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=play]").TextContent.Trim().Should().Be("PLAY K♠︎");
    cut.Find("[data-testid=play]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<CardRequest>(HttpMethod.Post, PlayCardPath).Should().Be(new CardRequest(Card.Parse("KS"))));
  }

  [Fact]
  public void PlayASelectedCardOnASecondTap()
  {
    var cut = Open(AnasTurnToFollowSpades());
    Api.Reply(HttpMethod.Post, PlayCardPath, new PlayCardResponse(Code, Ana, Card.Parse("10S"), GameStage.Playing, 1, 3, null, 18, 24, null));

    cut.Find("[data-testid=card-10S]").Click();
    cut.Find("[data-testid=card-10S]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<CardRequest>(HttpMethod.Post, PlayCardPath)!.Card.Should().Be(Card.Parse("10S")));
  }

  [Fact]
  public void HintInsteadOfSendingACardThatCantBePlayed()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=card-AH]").Click();

    cut.Find("[data-testid=card-AH] [data-testid=card-hint]").TextContent.Should().Be("Follow ♠︎");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void LockCardsThatCantBePlayedInGuidedMode()
  {
    Settings.SetGuided(true);

    var cut = Open(AnasTurnToFollowSpades());

    cut.FindAll("[data-testid=hand] .state-locked").Select(c => c.GetAttribute("data-testid")).Should().Equal("card-JH", "card-JD", "card-AH");
  }

  [Fact]
  public void WaitQuietlyWhileItIsSomeoneElsesTurn()
  {
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    cut.Find("[data-testid=hand]").ClassList.Should().NotContain("active", "a card may be chosen early (EarlyPickShould), but the hand isn't the control for a move");
    cut.Find("[data-testid=status]").TextContent.Should().Be("Waiting for Ben to play");
    cut.Find("[data-testid=play]").HasAttribute("disabled").Should().BeTrue();
  }

  [Fact]
  public void ShowARejectionInTheStatusLine()
  {
    var cut = Open(AnasTurnToFollowSpades());
    Api.Reject(HttpMethod.Post, PlayCardPath, nameof(NotYourTurn));

    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=play]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").TextContent.Should().Be("It's not your turn."));
    cut.Find("[data-testid=status]").ClassList.Should().Contain("error");
  }

  [Fact]
  public void LetGoOfACardTheServerRefused()
  {
    var cut = Open(AnasTurnToFollowSpades());
    Api.Reject(HttpMethod.Post, PlayCardPath, nameof(NotYourTurn));

    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=play]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").ClassList.Should().Contain("error"));
    cut.WaitForAssertion(() => cut.Find("[data-testid=hand]").ClassList.Should().Contain("active", "the hand takes taps again"));
    cut.FindAll("[data-testid=hand] .state-selected").Should().BeEmpty();
    cut.Find("[data-testid=play]").TextContent.Trim().Should().Be("PLAY");
  }

  [Fact]
  public async Task ReReadTheGameWhenTheHubSaysItChanged()
  {
    var cut = Open(AnasTurnToFollowSpades() with { CurrentSeat = 3, CurrentTrick = new TrickView(1, [new(1, Card.Parse("QS")), new(2, Card.Parse("9S"))], null) });

    Api.Game = AnasTurnToFollowSpades();
    await cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.Find("[data-testid=trick-right] [data-testid=card-AS]"));
  }

  [Fact]
  public void OpenTheGameInfoFromTheRoundButtonAndFromLast()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=game-info]").Click();
    cut.Find("[data-testid=game-info-sheet]").Should().NotBeNull();
    cut.Find("[data-testid=close-game-info]").Click();
    cut.FindAll("[data-testid=game-info-sheet]").Should().BeEmpty();

    cut.Find("[data-testid=last-trick]").Click();
    cut.Find("[data-testid=sheet-last-trick] [data-testid=card-AC]").Should().NotBeNull();
  }

  [Fact]
  public async Task StopListeningWhenLeft()
  {
    Open(AnasTurnToFollowSpades());

    await DisposeComponentsAsync();

    Hub.Disconnected.Should().BeTrue();
  }

  [Fact]
  public void MoveTheFocusBackOutOfTheGameInfoWhenItCloses()
  {
    var cut = Open(AnasTurnToFollowSpades());
    cut.Find("[data-testid=game-info]").Click();
    var opened = JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

    cut.Find("[data-testid=game-info-sheet]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    cut.FindAll("[data-testid=game-info-sheet]").Should().BeEmpty();
    JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus").Should().Be(opened + 1, "the ⓘ gets the focus back");
  }
}
