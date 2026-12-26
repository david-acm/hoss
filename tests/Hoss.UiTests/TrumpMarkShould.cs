using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// Trump on the table (design option C): the trump suit pressed into the felt as a watermark while the hand is played
/// (and under its summary), a band along the foot of every trump card (both bars included), a preview of that band
/// while the bid winner picks a suit, and the suit beside the winning bid and in the hand's summary line. The two
/// pills that said it in words are gone.
/// </summary>
public sealed class TrumpMarkShould : UiTest
{
  private const int Ana = 1;

  private static GameResponse NamingTrump(int winnerSeat = 0) =>
    Dealt(GameStage.SelectingTrump, dealer: 3, current: winnerSeat, "JH", "JD", "AH", "KS", "10S", "9C") with
    {
      Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass), new(4, 3, Bid.Three), new(1, 0, Bid.Four)],
      WinningBid = new BidView(Four[winnerSeat].PlayerId, winnerSeat, Bid.Four),
    };

  private IRenderedComponent<Game> Open(GameResponse game, int playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  [Fact]
  public void LeaveTheFeltBareWhileBidsGoRound()
  {
    Open(AnasBidToBeatThree()).FindAll("[data-testid=trump-mark]").Should().BeEmpty();
  }

  [Fact]
  public void LeaveTheFeltBareWhileTrumpIsBeingNamed()
  {
    Open(NamingTrump()).FindAll("[data-testid=trump-mark]").Should().BeEmpty();
  }

  /// <summary>Owner: nothing about trump on the felt until it is confirmed, not even a preview of the suit the picker tapped.</summary>
  [Fact]
  public void LeaveTheFeltBareOnThePickersScreenAfterASuitIsTapped()
  {
    var cut = Open(NamingTrump());

    cut.Find("[data-testid=trump-suit-Diamonds]").Click();

    cut.FindAll("[data-testid=table] [data-testid=trump-mark], [data-testid=table] [data-suit]").Should().BeEmpty();
    cut.FindAll("[data-testid=hand] [data-testid=trump-band]").Should().NotBeEmpty("the band previews in the picker's hand, not on the felt");
  }

  [Fact]
  public void PressTheTrumpSuitIntoTheFeltDuringTheHossSwap()
  {
    var mark = Open(HossSwap(["AS", "KS", "QS", "JS", "JC", "9H"])).Find("[data-testid=table] [data-testid=trump-mark]");

    mark.GetAttribute("data-suit").Should().Be("Spades");
    mark.GetAttribute("role").Should().Be("img");
    mark.GetAttribute("aria-label").Should().Be("Spades is trump");
  }

  [Fact]
  public void PressTheTrumpSuitIntoTheFeltWhileTheHandIsPlayed()
  {
    var mark = Open(AnasTurnToFollowSpades()).Find("[data-testid=table] [data-testid=trump-mark]");

    mark.GetAttribute("data-suit").Should().Be("Hearts");
    mark.GetAttribute("aria-label").Should().Be("Hearts is trump");
  }

  [Fact]
  public void KeepTheLastHandsTrumpUnderItsSummary()
  {
    var cut = Open(Scored() with { LastHand = Scored().LastHand! with { Trump = Suit.Clubs } });

    cut.Find("[data-testid=hand-summary]");
    cut.Find("[data-testid=trump-mark]").GetAttribute("data-suit").Should().Be("Clubs");
  }

  [Fact]
  public void ShowNoTrumpBeforeTheFirstDeal()
  {
    Open(Dealt(GameStage.ReadyToDeal, current: 3)).FindAll("[data-testid=trump-mark]").Should().BeEmpty();
  }

  [Fact]
  public async Task ClearTheTrumpWithTheNextDeal()
  {
    var cut = Open(Scored());

    await PushAsync(cut, Bidding(dealer: 3, current: 0) with { HandNumber = 10 });

    cut.FindAll("[data-testid=trump-mark]").Should().BeEmpty();
  }

  [Fact]
  public void StandStillWhenATableIsFirstShownWithTrump()
  {
    Open(AnasTurnToFollowSpades()).Find("[data-testid=trump-mark]").HasAttribute("data-reveal").Should().BeFalse();
  }

  [Fact]
  public async Task RevealTheTrumpOnceWhenItIsNamed()
  {
    var cut = Open(NamingTrump(winnerSeat: 1));

    await PushAsync(cut, Playing(["JH", "JD", "AH", "KS", "10S", "9C"], current: 1, leader: 1, plays: [], trump: Suit.Diamonds));

    cut.Find("[data-testid=trump-mark]").GetAttribute("data-reveal").Should().Be("true");
  }

  [Fact]
  public async Task KeepTheRevealedMarkStillAsPlayGoesOn()
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, AnasTurnToFollowSpades() with { CurrentSeat = 1 });

    cut.Find("[data-testid=trump-mark]").HasAttribute("data-reveal").Should().BeFalse();
  }

  [Fact]
  public void SayTrumpWithoutThePills()
  {
    Open(AnasTurnToFollowSpades()).FindAll("[data-testid=table-pills], [data-testid=trump-pill], [data-testid=asked-pill]").Should().BeEmpty();
  }

  [Fact]
  public void SayTrumpWithoutAPillDuringTheSwap()
  {
    Open(HossSwap(["AS", "KS", "QS", "JS", "JC", "9H"])).FindAll("[data-testid=table-pills], [data-testid=trump-pill]").Should().BeEmpty();
  }

  /// <summary>Clubs are trump: the left bar (J♠) is trump too, A♥ is not; in the trick Q♣ is, and in the last trick A♣.</summary>
  [Fact]
  public void BandExactlyTheTrumpCardsBothBarsIncluded()
  {
    var game = Playing(["JS", "JC", "9C", "AH", "KD"], current: 0, leader: 1, plays: [(1, "QC"), (2, "AD")], trump: Suit.Clubs);
    var cut = Open(game);

    Banded(cut, "[data-testid=hand]").Should().BeEquivalentTo("JS", "JC", "9C");
    Banded(cut, ".felt [data-testid=trick-area]").Should().BeEquivalentTo("QC");
    Banded(cut, "[data-testid=panel-last-trick]").Should().BeEquivalentTo("AC", "10C", "KC", "9C");
  }

  [Fact]
  public void NameTheTrumpCardsForScreenReaders()
  {
    var cut = Open(Playing(["JS", "AH"], current: 1, leader: 1, plays: [], trump: Suit.Clubs));

    cut.Find("[data-testid=hand] [data-testid=card-JS]").GetAttribute("aria-label").Should().Be("Jack of spades, left bar, trump, you can choose it for your turn");
    cut.Find("[data-testid=hand] [data-testid=card-AH]").GetAttribute("aria-label").Should().Be("Ace of hearts, you can choose it for your turn");
  }

  [Fact]
  public void BandTheLastTricksTrumpsUnderTheSummary()
  {
    var game = Scored() with { LastTrick = new TrickView(1, [new(1, Card.Parse("AH")), new(2, Card.Parse("JD")), new(3, Card.Parse("KC")), new(0, Card.Parse("9S"))], WonBy: 1) };

    Banded(Open(game), "[data-testid=panel-last-trick]").Should().BeEquivalentTo("AH", "JD");
  }

  [Fact]
  public void BandNoCardBeforeASuitIsPicked()
  {
    Open(NamingTrump()).FindAll("[data-testid=trump-band]").Should().BeEmpty();
  }

  [Theory]
  [InlineData("Diamonds", new[] { "JH", "JD" })]
  [InlineData("Hearts", new[] { "JH", "JD", "AH" })]
  [InlineData("Spades", new[] { "KS", "10S" })]
  [InlineData("Clubs", new[] { "9C" })]
  public void PreviewTheBandOnTheCardsThatWouldBeTrumpForThePickedSuit(string suit, string[] trumps)
  {
    var cut = Open(NamingTrump());

    cut.Find($"[data-testid=trump-suit-{suit}]").Click();

    Banded(cut, "[data-testid=hand]").Should().BeEquivalentTo(trumps);
    cut.FindAll("[data-testid=hand] [data-trump]").Select(c => c.GetAttribute("data-trump")).Should().AllBe("preview");
  }

  [Fact]
  public void FollowThePickWhenAnotherSuitIsTapped()
  {
    var cut = Open(NamingTrump());

    cut.Find("[data-testid=trump-suit-Spades]").Click();
    cut.Find("[data-testid=trump-suit-Clubs]").Click();

    Banded(cut, "[data-testid=hand]").Should().BeEquivalentTo("9C");
  }

  [Fact]
  public void PreviewNothingForThePlayersWhoWait()
  {
    Open(NamingTrump(winnerSeat: 1)).FindAll("[data-testid=trump-band]").Should().BeEmpty();
  }

  [Fact]
  public void PutTheTrumpBesideTheWinningBid()
  {
    var cut = Open(AnasTurnToFollowSpades());

    var tag = cut.Find("[data-testid=table] .my-bid [data-testid=won-bid]");
    TextOf(tag).Should().Be("YOU bid 4");
    var suit = tag.QuerySelector("[data-testid=won-bid-suit]")!;
    suit.GetAttribute("data-suit").Should().Be("Hearts");
    suit.GetAttribute("aria-label").Should().Be("Hearts trump");
  }

  [Fact]
  public void PutTheTrumpBesideAHossBidDuringTheSwap()
  {
    var tag = Open(HossSwap(["AS", "KS", "QS", "JS", "JC", "9H"])).Find(".my-bid [data-testid=won-bid]");

    TextOf(tag).Should().Be("YOU bid Hoss");
    tag.QuerySelector("[data-testid=won-bid-suit]")!.GetAttribute("data-suit").Should().Be("Spades");
  }

  [Fact]
  public void PutNoSuitBesideTheBidBeforeTrumpIsNamed()
  {
    Open(NamingTrump(winnerSeat: 1)).FindAll("[data-testid=won-bid-suit]").Should().BeEmpty();
  }

  [Fact]
  public void NameTheTrumpInTheHandsSummary()
  {
    var cut = Open(Scored(bidder: 2, bid: Bid.Two, taken: 6, points: 2));

    cut.Find("[data-testid=summary-line]").TextContent.Should().Be($"Cy bid 2 {CardText.Symbol(Suit.Hearts)} · took 6");
  }

  [Fact]
  public void ShowTheWholeTrumpNameWithItsSuitInTheSidePanel()
  {
    var trump = Open(Playing(["AH"], current: 1, leader: 1, plays: [], trump: Suit.Diamonds)).Find("[data-testid=panel-trump]");

    TextOf(trump).Should().Be("Diamonds");
    trump.QuerySelector(".suit-icon").Should().NotBeNull();
    trump.ClassList.Should().Contain("trump-fact");
  }

  private static IEnumerable<string> Banded(IRenderedComponent<Game> cut, string within) =>
    cut.FindAll($"{within} [data-testid=trump-band]").Select(b => b.ParentElement!.GetAttribute("data-testid")!["card-".Length..]);
}
