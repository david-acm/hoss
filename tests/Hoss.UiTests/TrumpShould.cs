using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.SelectTrump;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The trump screen: the bid winner picks one of the four suits on the table and confirms it with the main
/// button, holding their hand; everyone else sees who won the bid and who is naming trump.
/// </summary>
public sealed class TrumpShould : UiTest
{
  private const int Ana = 1;

  private static string TrumpPath(int playerId = Ana) => $"/api/games/{Code}/players/{playerId}/trump";

  /// <summary>Bidding is over: <paramref name="winnerSeat"/> won it with <paramref name="bid"/> and names trump.</summary>
  private static GameResponse NamingTrump(int winnerSeat = 0, Bid bid = Bid.Four) =>
    Dealt(GameStage.SelectingTrump, dealer: 3, current: winnerSeat, "JH", "JD", "AH", "KS", "10S", "9C") with
    {
      Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass), new(4, 3, Bid.Three), new(1, 0, Bid.Four)],
      WinningBid = new BidView(Four[winnerSeat].PlayerId, winnerSeat, bid),
    };

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  [Fact]
  public void OfferTheBidWinnerTheFourSuitsWhileShowingTheirHand()
  {
    var cut = Open(NamingTrump());

    cut.FindAll("[data-testid=stage-placeholder]").Should().BeEmpty();
    cut.Find("[data-testid=trump-choice]").GetAttribute("data-stage").Should().Be("SelectingTrump");
    cut.FindAll("[data-testid^=trump-suit-]").Select(b => TextOf(b)).Should().Equal("HEARTS", "DIAMONDS", "SPADES", "CLUBS");
    cut.FindAll("[data-testid=hand] [data-testid^=card-]").Should().HaveCount(6);
    cut.FindAll("[data-testid=hand] button").Should().BeEmpty("the hand is shown, not played, while naming trump");
  }

  [Fact]
  public void SayWhoWonTheBidAndAskForTrump()
  {
    var cut = Open(NamingTrump());

    cut.Find("[data-testid=trump-title]").TextContent.Should().Be("NAME TRUMP");
    cut.Find("[data-testid=trump-bid]").TextContent.Should().Be("YOU WON THE BID AT 4");
    cut.Find("[data-testid=status]").TextContent.Should().Be("NAME TRUMP");
    cut.Find("[data-testid=my-badge]").ClassList.Should().Contain("turn");
  }

  [Fact]
  public void WaitForASuitBeforeConfirming()
  {
    var cut = Open(NamingTrump());

    var confirm = cut.Find("[data-testid=confirm-trump]");
    confirm.HasAttribute("disabled").Should().BeTrue();
    TextOf(confirm).Should().Be("CONFIRM");
  }

  [Fact]
  public void MarkTheChosenSuitAndNameItOnTheConfirmButton()
  {
    var cut = Open(NamingTrump());

    cut.Find("[data-testid=trump-suit-Hearts]").Click();

    var hearts = cut.Find("[data-testid=trump-suit-Hearts]");
    hearts.GetAttribute("aria-pressed").Should().Be("true");
    hearts.GetAttribute("aria-label").Should().Be("Trump hearts, selected");
    cut.Find("[data-testid=trump-suit-Spades]").GetAttribute("aria-pressed").Should().Be("false");
    var confirm = cut.Find("[data-testid=confirm-trump]");
    confirm.HasAttribute("disabled").Should().BeFalse();
    TextOf(confirm).Should().Be("CONFIRM HEARTS");
  }

  [Fact]
  public void SendTheChosenSuitOnConfirm()
  {
    var cut = Open(NamingTrump());
    Api.Reply(HttpMethod.Post, TrumpPath(), new SelectTrumpResponse(Code, Ana, Suit.Spades, GameStage.Playing, 0));

    cut.Find("[data-testid=trump-suit-Hearts]").Click();
    cut.Find("[data-testid=trump-suit-Spades]").Click();
    cut.Find("[data-testid=confirm-trump]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<TrumpRequest>(HttpMethod.Post, TrumpPath()).Should().Be(new TrumpRequest(Suit.Spades)));
  }

  [Fact]
  public void MoveOnToPlayOnceTrumpIsNamed()
  {
    var cut = Open(NamingTrump());
    Api.Reply(HttpMethod.Post, TrumpPath(), new SelectTrumpResponse(Code, Ana, Suit.Hearts, GameStage.Playing, 0));
    Api.Game = Playing(["JH", "JD", "AH", "KS", "10S", "9C"], current: 0, leader: 0, plays: []);

    cut.Find("[data-testid=trump-suit-Hearts]").Click();
    cut.Find("[data-testid=confirm-trump]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=trump-mark]").GetAttribute("data-suit").Should().Be("Hearts"));
    cut.FindAll("[data-testid=trump-choice]").Should().BeEmpty();
  }

  [Fact]
  public void ShowARejectionInTheStatusLine()
  {
    var cut = Open(NamingTrump());
    Api.Reject(HttpMethod.Post, TrumpPath(), nameof(WrongStage));

    cut.Find("[data-testid=trump-suit-Clubs]").Click();
    cut.Find("[data-testid=confirm-trump]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").TextContent.Should().Be("That can't be done right now."));
    cut.Find("[data-testid=status]").ClassList.Should().Contain("error");
  }

  [Fact]
  public void ShowEveryoneElseWhoIsNamingTrump()
  {
    var cut = Open(NamingTrump(winnerSeat: 1, bid: Bid.Two));

    cut.FindAll("[data-testid=trump-title]").Should().BeEmpty("the status line already says who is naming trump");
    cut.Find("[data-testid=trump-bid]").TextContent.Should().Be("BEN · BID 2");
    cut.Find("[data-testid=status]").TextContent.Should().Be("Waiting for Ben to name trump");
    cut.FindAll("[data-testid^=trump-suit-]").Should().BeEmpty();
    cut.FindAll("[data-testid=confirm-trump]").Should().BeEmpty();
    cut.FindAll("[data-testid=hand] [data-testid^=card-]").Should().HaveCount(6, "everyone holds their cards while trump is named");
  }

  [Fact]
  public void NameTheBidOfAPlayerGoingAlone()
  {
    var cut = Open(NamingTrump(winnerSeat: 2, bid: Bid.DoubleHoss));

    cut.Find("[data-testid=trump-bid]").TextContent.Should().Be("CY · DOUBLE HOSS");
  }

  [Fact]
  public void ShowASpectatorWhoIsNamingTrump()
  {
    Api.Game = NamingTrump() with { Hand = [] };
    Navigation.NavigateTo($"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));

    cut.Find("[data-testid=trump-bid]").TextContent.Should().Be("ANA · BID 4");
    cut.FindAll("[data-testid^=trump-suit-]").Should().BeEmpty();
  }
}
