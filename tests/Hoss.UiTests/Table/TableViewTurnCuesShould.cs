using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The line above the hand: what to do when it is your move, whom the table waits for when it isn't, and
/// who is winning the trick in progress. Ana (seat 0) and Cy (seat 2) are partners against Ben (1) and Dee (3).
/// </summary>
public sealed class TableViewTurnCuesShould
{
  private const int Ana = 1, Ben = 2, Cy = 3, Dee = 4;

  private static readonly PartnerAsk BestSpade = new(PartnerCardRequest.BestOf, Suit.Spades);

  public static TheoryData<string, GameResponse, int, string> YourMoves => new()
  {
    { "bid", Bidding(dealer: 3, current: 0), Ana, "YOUR BID" },
    { "name trump", Naming(winner: 0), Ana, "NAME TRUMP" },
    { "swap: the lone player", HossSwap(["AH"]), Ana, "PICK A CARD TO GIVE UP" },
    { "swap: the partner", HossSwap(["AH"], BestSpade), Cy, "GIVE A CARD TO ANA" },
    { "play", AnasTurnToFollowSpades(), Ana, "PICK A CARD TO PLAY" },
    { "the first deal", Dealt(GameStage.ReadyToDeal, dealer: 0), Ana, "DEAL" },
    { "the deal after a scored hand", Scored(dealer: 0), Ana, "NEXT HAND" },
  };

  [Theory]
  [MemberData(nameof(YourMoves))]
  public void SayExactlyWhatToDoWhenItIsYourMove(string move, GameResponse game, int viewer, string banner)
  {
    var view = TableView.For(game, viewer);

    view.IsMyMove.Should().BeTrue(move);
    view.Status.Line.Should().Be(banner, move);
  }

  public static TheoryData<string, GameResponse, int, string> OtherMoves => new()
  {
    { "bid", Bidding(dealer: 2, current: 3), Ana, "Waiting for Dee to bid" },
    { "name trump", Naming(winner: 1), Ana, "Waiting for Ben to name trump" },
    { "swap: the lone player deciding", HossSwap(["AH"]), Ben, "Waiting for Ana to swap" },
    { "swap: the partner giving", HossSwap(["AH"], BestSpade), Ana, "Waiting for Cy to swap" },
    { "play", AnasTurnToFollowSpades() with { CurrentSeat = 1 }, Ana, "Waiting for Ben to play" },
    { "deal", Dealt(GameStage.ReadyToDeal, dealer: 3), Ana, "Waiting for Dee to deal" },
    { "deal after a scored hand", Scored(dealer: 3), Cy, "Waiting for Dee to deal" },
  };

  [Theory]
  [MemberData(nameof(OtherMoves))]
  public void NameWhoTheTableWaitsForWhenItIsNotYourMove(string move, GameResponse game, int viewer, string waiting)
  {
    var view = TableView.For(game, viewer);

    view.IsMyMove.Should().BeFalse(move);
    view.Status.Line.Should().Be(waiting, move);
  }

  public static TheoryData<string, GameResponse, int, string> NobodysMove => new()
  {
    { "the lobby", Dealt(GameStage.Lobby), Ana, "WAITING FOR PLAYERS" },
    { "won, by the player who won it", Won(Team.NorthSouth), Ana, "WE WON THE GAME" },
    { "won, by their partner", Won(Team.NorthSouth), Cy, "WE WON THE GAME" },
    { "lost, on one side", Won(Team.NorthSouth), Ben, "THEY WON THE GAME" },
    { "lost, on the other side", Won(Team.EastWest), Ana, "THEY WON THE GAME" },
    { "won, on the other side", Won(Team.EastWest), Dee, "WE WON THE GAME" },
  };

  [Theory]
  [MemberData(nameof(NobodysMove))]
  public void SayWhereTheGameStandsWhenItIsNobodysMove(string moment, GameResponse game, int viewer, string line)
  {
    var view = TableView.For(game, viewer);

    view.IsMyMove.Should().BeFalse(moment);
    view.Status.Line.Should().Be(line, moment);
    view.Status.Detail.Should().BeNull(moment);
  }

  [Fact]
  public void TellAPlayerWhoLeftThatTheirSeatWaits()
  {
    var game = Bidding(dealer: 3, current: 0);

    TableView.For(game with { Players = [.. Four.Select(p => p.PlayerId == Ana ? p with { Left = true } : p)] }, Ana)
      .Status.Line.Should().Be("YOU LEFT THE GAME");
  }

  /// <summary>Only the dealer must bid once everyone has passed; a bidder before them may still pass.</summary>
  [Fact]
  public void TellNoOtherBidderThatTheyMustBid()
  {
    var view = TableView.For(Bidding(dealer: 2, current: 0, (3, Bid.Pass)), Ana);

    view.Status.Line.Should().Be("YOUR BID");
    view.Status.Detail.Should().BeNull();
  }

  [Fact]
  public void GiveNoMoveToAWatcher()
  {
    var view = TableView.For(Bidding(dealer: 3, current: 0), playerId: null);

    view.IsMyMove.Should().BeFalse();
    view.Status.Line.Should().Be("Waiting for Ana to bid");
  }

  [Fact]
  public void FindTheCardWinningSoFarByRank()
  {
    // Hearts trump: Ben led Q♠, Cy 9♠, Dee A♠.
    var view = TableView.For(AnasTurnToFollowSpades(), Ana);

    view.WinningSeat.Should().Be(3);
    view.Status.Detail.Should().Be("Dee is winning with A♠︎");
    view.TrickSlots.Single(s => s.Seat == 3).Tag.Should().Be("WINNING");
    view.TrickSlots.Where(s => s.Seat != 3).Select(s => s.Tag).Should().AllBe(null);
  }

  [Fact]
  public void LetALowTrumpBeatTheAceOfTheSuitAsked()
  {
    // Hearts trump: Ben led A♠, Cy K♠, Dee trumps with the 9♥.
    var view = TableView.For(Playing(["KC"], current: 0, leader: 1, plays: [(1, "AS"), (2, "KS"), (3, "9H")]), Ana);

    view.WinningSeat.Should().Be(3);
    view.Status.Detail.Should().Be("Dee is winning with 9♥︎");
  }

  [Fact]
  public void CountTheLeftBarAsTrump()
  {
    // Hearts trump: Ben led A♥, Cy played the J♦, the left bar: the second-best trump.
    var view = TableView.For(Playing(["KC"], current: 3, leader: 1, plays: [(1, "AH"), (2, "JD")]), Ana);

    view.WinningSeat.Should().Be(2);
    view.Status.Detail.Should().Be("Your team is winning this trick");
    view.TrickSlots.Single(s => s.Seat == 2).Should().Match<TrickSlot>(s => s.Tag == "WINNING" && s.Ours);
  }

  [Fact]
  public void LetTheRightBarBeatTheLeftBar()
  {
    // Hearts trump: Ben led the J♦ (left bar), Cy the J♥ (right bar).
    var view = TableView.For(Playing(["KC"], current: 3, leader: 1, plays: [(1, "JD"), (2, "JH")]), Dee);

    view.WinningSeat.Should().Be(2);
    view.Status.Detail.Should().Be("Cy is winning with J♥︎");
    view.TrickSlots.Single(s => s.Seat == 2).Ours.Should().BeFalse("Cy is on Dee's other team");
  }

  [Fact]
  public void SayYourTeamIsWinningWhenYouLeadTheTrick()
  {
    var view = TableView.For(Playing(["KC"], current: 2, leader: 0, plays: [(0, "AS"), (1, "9S")]), Ana);

    view.Status.Detail.Should().Be("Your team is winning this trick");
  }

  [Fact]
  public void NameNoWinnerBeforeTheSecondCard()
  {
    var view = TableView.For(Playing(["KS"], current: 2, leader: 1, plays: [(1, "AS")]), Ana);

    view.WinningSeat.Should().BeNull();
    view.TrickSlots.Select(s => s.Tag).Should().AllBe(null);
  }

  [Fact]
  public void TellTheBidderWhatToBeat()
  {
    TableView.For(AnasBidToBeatThree(), Ana).Status.Detail.Should().Be("Beat 3");
    TableView.For(Bidding(dealer: 0, current: 0, (1, Bid.Hoss)), Ana).Status.Detail.Should().Be("Overcall or pass");
    TableView.For(Bidding(dealer: 3, current: 0), Ana).Status.Detail.Should().BeNull();
    TableView.For(AnasBidToBeatThree(), Ben).Status.Detail.Should().BeNull();
  }

  [Fact]
  public void SayWhichSuitToFollowWhileNoCardIsWinningYet()
  {
    TableView.For(Playing(["KS", "AH"], current: 0, leader: 3, plays: [(3, "QS")]), Ana).Status.Detail.Should().Be("Follow ♠︎");
  }

  [Fact]
  public void MarkTheCardsTheAdviceSaysWouldBeatYourPartner()
  {
    // Hearts trump: Cy led K♠, Dee 9♠; the server's advice tags A♠, the one that beats Cy.
    var game = Playing(["AS", "10S", "JH", "KC"], current: 0, leader: 2, plays: [(2, "KS"), (3, "9S")])
      with { Advice = new Advice(AdviceReason.PartnerWinning) { Card = Card.Parse("10S"), BeatsPartner = Cards("AS") } };

    var view = TableView.For(game, Ana);

    view.Status.Detail.Should().Be("Your team is winning this trick");
    view.BeatsPartner.Should().BeEquivalentTo(Cards("AS"));
  }

  [Fact]
  public void MarkNothingWithoutAdvice()
  {
    // The same trick read without advice (Guided off): the app works none of it out itself.
    var view = TableView.For(Playing(["AS", "10S", "JH", "KC"], current: 0, leader: 2, plays: [(2, "KS"), (3, "9S")]), Ana);

    view.BeatsPartner.Should().BeEmpty();
  }

  [Fact]
  public void MarkNothingWhenAnOpponentIsWinning()
  {
    // Hearts trump: Cy led 9♠, Dee A♠ takes it so far.
    var view = TableView.For(Playing(["KS", "10S"], current: 0, leader: 2, plays: [(2, "9S"), (3, "AS")]), Ana);

    view.BeatsPartner.Should().BeEmpty();
  }

  [Fact]
  public void MarkNothingWhenItIsNotYourTurn()
  {
    var view = TableView.For(Playing(["AS"], current: 1, leader: 2, plays: [(2, "KS"), (3, "9S")]) with { CurrentSeat = 1 }, Ana);

    view.BeatsPartner.Should().BeEmpty();
  }

  private static GameResponse Naming(int winner) =>
    Bidding(dealer: 3, current: winner, (winner, Bid.Three)) with
    {
      Stage = GameStage.SelectingTrump,
      WinningBid = new BidView(winner + 1, winner, Bid.Three),
    };
}
