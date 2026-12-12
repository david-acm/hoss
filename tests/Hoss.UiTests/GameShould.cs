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

    cut.Find("[data-testid=deal]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=stage-placeholder]").GetAttribute("data-stage").Should().Be("Bidding"));
    Api.BodyOf<DealHand>(HttpMethod.Post, $"/api/games/{Code}/hands").Should().Be(new DealHand(new PlayerId(Ana)));
    cut.FindAll("[data-testid=hand] [data-testid^=card-]").Should().HaveCount(2, "the hand shows while bidding");
  }

  [Fact]
  public void ShowEveryoneElseWhoIsDealing()
  {
    var cut = Open(Dealt(GameStage.ReadyToDeal, dealer: 3));

    cut.FindAll("[data-testid=deal]").Should().BeEmpty();
    cut.Find("[data-testid=status]").TextContent.Should().Be("WAITING FOR DEE TO DEAL");
  }

  [Theory]
  [InlineData(GameStage.Bidding, "Bidding")]
  [InlineData(GameStage.SelectingTrump, "SelectingTrump")]
  [InlineData(GameStage.Exchanging, "Exchanging")]
  [InlineData(GameStage.Finished, "Finished")]
  public void HoldAPlaceForTheScreensStillToCome(GameStage stage, string placeholder)
  {
    var cut = Open(Dealt(stage, current: 1, hand: ["JH"]));

    cut.Find("[data-testid=stage-placeholder]").GetAttribute("data-stage").Should().Be(placeholder);
    cut.FindAll("[data-testid=trick-area]").Should().BeEmpty();
  }

  [Fact]
  public void HoldAPlaceForTheHandSummary()
  {
    var game = Dealt(GameStage.ReadyToDeal, dealer: 0) with
    {
      LastHand = new HandResultView(1, new BidView(1, 0, Bid.Four), Team.NorthSouth, Suit.Hearts, null, 5, new TricksView(5, 1)),
    };

    var cut = Open(game);

    cut.Find("[data-testid=stage-placeholder]").GetAttribute("data-stage").Should().Be("Summary");
    cut.Find("[data-testid=deal]").Should().NotBeNull("the dealer deals the next hand from there");
  }

  [Fact]
  public void LayOutTheTrickWithTrumpAndTheSuitAsked()
  {
    var cut = Open(AnasTurnToFollowSpades());

    TextOf(cut.Find("[data-testid=trump-pill]")).Should().Be("Hearts is trump");
    TextOf(cut.Find("[data-testid=asked-pill]")).Should().Be("Spades were asked");
    cut.Find("[data-testid=trick-left] [data-testid=card-QS]").Should().NotBeNull();
    cut.Find("[data-testid=trick-right] [data-testid=card-tag]").TextContent.Should().Be("HIGH");
    cut.Find("[data-testid=need]").TextContent.Should().Be("NEED 4");
    cut.Find("[data-testid=status]").TextContent.Should().Be("YOUR TURN · FOLLOW ♠︎");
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

    cut.FindAll("[data-testid=hand] button").Should().BeEmpty();
    cut.Find("[data-testid=status]").TextContent.Should().Be("WAITING FOR BEN");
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
}
