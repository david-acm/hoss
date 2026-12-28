using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// <see cref="PushedView"/>: when a push can stand in for a seat's own read, and what that seat then sees (#405,
/// docs/decisions/0011-apply-the-push.md). No view means the seat reads the game again. The viewer is Ana (player 1, seat 0)
/// unless a test says otherwise. What <see cref="GameSession"/> does around it (the flag, older pushes, errors) is
/// <see cref="PushPayloadShould"/>'s.
/// </summary>
public sealed class PushedViewShould
{
  private const int Ana = 1, Cy = 3, Stranger = 9;

  /// <summary>Dee led Q♠ and Ben is to play; Ana holds five cards and plays to this trick later.</summary>
  private static GameResponse BensTurn() =>
    Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 1, leader: 3, plays: [(3, "QS")]) with { Version = 10 };

  /// <summary>Ana went Hoss and swapped a card with Cy, who sits out. She led A♠; Ben is to play.</summary>
  private static GameResponse AnaAlone(int northSouth = 0, int eastWest = 0) => BensTurn() with
  {
    Hand = Cards("JH", "JD", "AH", "KS", "10S"),
    LoneSeat = 0,
    SittingOut = 2,
    WinningBid = new BidView(1, 0, Bid.Hoss),
    CurrentTrick = new TrickView(0, [new PlayView(0, Card.Parse("AS"))], WonBy: null),
    NextPlays = [],
    TricksTaken = new TricksView(northSouth, eastWest),
  };

  /// <summary><paramref name="game"/> as the server pushes it one move later, with <paramref name="current"/> to move: public, so nobody's cards.</summary>
  private static GameResponse PushOf(GameResponse game, int current = 2) => game with
  {
    Hand = [],
    ReceivedCard = null,
    LegalPlays = [],
    NextPlays = [],
    LegalBids = [],
    Advice = null,
    CurrentSeat = current,
    Version = game.Version + 1,
    TraceParent = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01",
  };

  private static GameResponse WithSeat(GameResponse game, int seat, Func<PlayerView, PlayerView> change) =>
    game with { Players = [.. game.Players.Select(p => p.Seat == seat ? change(p) : p)] };

  /// <summary>What <paramref name="player"/> sees after the push, or null when their app reads the game again.</summary>
  private static GameResponse? View(GameResponse shown, GameResponse pushed, int? player = Ana) =>
    PushedView.For(shown, pushed, player);

  [Fact]
  public void ShowTheMoveAndKeepTheSeatsOwnCards()
  {
    var pushed = PushOf(BensTurn()) with { Scores = new ScoresView(19, 24) };

    var view = View(BensTurn(), pushed)!;

    view.CurrentSeat.Should().Be(2);
    view.Version.Should().Be(11);
    view.Scores.Should().Be(new ScoresView(19, 24), "the rest of the table is the push's");
    view.Hand.Should().Equal(Cards("JH", "JD", "AH", "KS", "10S"));
    view.TraceParent.Should().BeNull("it belongs to the push, not to the view");
  }

  [Fact]
  public void KeepTheCardThePartnerGave()
  {
    var shown = AnaAlone(northSouth: 1) with { ReceivedCard = Card.Parse("AS") };

    View(shown, PushOf(shown, current: 3))!.ReceivedCard.Should().Be(Card.Parse("AS"));
  }

  [Fact]
  public void DropWhatHeldOnlyForTheSeatsOwnMove()
  {
    var anasBid = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "JD", "AH", "KS", "10S") with
    {
      AskedSeats = [0],
      LegalBids = [Bid.Pass, Bid.Two],
      Advice = new Advice(AdviceReason.TooWeak) { Bid = Bid.Pass },
    };

    var view = View(anasBid, PushOf(anasBid, current: 1) with { AskedSeats = [1] })!;

    view.LegalBids.Should().BeEmpty();
    view.LegalPlays.Should().BeEmpty();
    view.Advice.Should().BeNull();
  }

  [Fact]
  public void KeepTheCardsThatWillFollowWhileTheTrickGoesOn() =>
    View(BensTurn(), PushOf(BensTurn()))!.NextPlays.Should().Equal(Cards("KS", "10S"));

  // Nobody's seat, or a seat that changed hands.

  [Fact]
  public void NotStandInForAViewerWithoutASeat()
  {
    View(BensTurn(), PushOf(BensTurn()), player: null).Should().BeNull();
    View(BensTurn(), PushOf(BensTurn()), player: Stranger).Should().BeNull("this player isn't at the table");
  }

  [Fact]
  public void NotStandInForASeatThatLeftOrIsGone()
  {
    View(BensTurn(), WithSeat(PushOf(BensTurn()), 0, p => p with { Left = true })).Should().BeNull();
    View(BensTurn(), PushOf(BensTurn()) with { Players = [.. Four.Skip(1)] }).Should().BeNull();
  }

  [Fact]
  public void StandInWhenSomeoneElseLeaves() =>
    View(BensTurn(), WithSeat(PushOf(BensTurn()), 3, p => p with { Left = true })).Should().NotBeNull();

  [Fact]
  public void NotStandInForAPlayerWhoChangedSeats()
  {
    // Ana and Cy trade seats, with the same number of cards.
    var traded = PushOf(BensTurn(), current: 1) with
    {
      Players = [Four[0] with { Seat = 2 }, Four[1], Four[2] with { Seat = 0 }, Four[3]],
    };

    View(BensTurn(), traded).Should().BeNull();
  }

  // The seat's cards may have changed.

  [Fact]
  public void NotStandInForAnotherHand() =>
    View(BensTurn(), PushOf(BensTurn()) with { HandNumber = 10 }).Should().BeNull();

  [Fact]
  public void NotStandInWhenTheSeatHoldsAnotherNumberOfCards()
  {
    View(BensTurn(), WithSeat(PushOf(BensTurn()), 0, p => p with { Cards = 4 })).Should().BeNull();
    View(BensTurn(), WithSeat(PushOf(BensTurn()), 1, p => p with { Cards = 4 })).Should().NotBeNull("Ben's cards aren't Ana's");
  }

  [Fact]
  public void NotStandInOnceTheLonePlayerHasAsked() =>
    View(BensTurn(), PushOf(BensTurn()) with { PartnerAsk = new PartnerAsk(PartnerCardRequest.Skip, null) }).Should().BeNull();

  [Theory]
  [InlineData(Ana)]
  [InlineData(Cy)]
  public void NotStandInForTheLonePlayerOrTheirPartnerBeforeATrickIsWon(int player) =>
    View(AnaAlone(), PushOf(AnaAlone(), current: 3), player).Should().BeNull("a card may have crossed the table unseen");

  [Theory]
  [InlineData(Ana, 1, 0)]
  [InlineData(Ana, 0, 1)]
  [InlineData(Cy, 1, 0)]
  [InlineData(Cy, 0, 1)]
  public void StandInForThemOnceEitherTeamHasATrick(int player, int northSouth, int eastWest)
  {
    var shown = AnaAlone(northSouth, eastWest);

    View(shown, PushOf(shown, current: 3), player).Should().NotBeNull();
  }

  /// <summary>
  /// A second screen on the seat that missed every push since the ask: the hand it shows is from before the swap, with
  /// as many cards as after it and the first trick.
  /// </summary>
  [Theory]
  [InlineData(Ana)]
  [InlineData(Cy)]
  public void NotStandInForThemWhenTheViewShownIsFromBeforeTheFirstTrick(int player) =>
    View(AnaAlone(), PushOf(AnaAlone(northSouth: 1), current: 3), player).Should().BeNull("the swap may have been missed");

  [Fact]
  public void StandInForTheOthersInALoneHand() =>
    View(AnaAlone(), PushOf(AnaAlone(), current: 1), player: 4).Should().NotBeNull("Dee's cards stay as dealt");

  [Fact]
  public void NotStandInWhenAHossLeavesThePartnerOut()
  {
    var bidding = Dealt(GameStage.Bidding, dealer: 3, current: 3, "AC", "KC", "JC", "10C", "9C");
    var hoss = PushOf(bidding, current: 0) with { Stage = GameStage.SelectingTrump, LoneSeat = 0, SittingOut = 2 };

    View(bidding, hoss, Cy).Should().BeNull();
  }

  // Only the seat's own read says what it may do.

  [Fact]
  public void NotStandInOnTheSeatsMove()
  {
    View(BensTurn(), PushOf(BensTurn(), current: 0)).Should().BeNull();
    View(BensTurn(), PushOf(BensTurn(), current: 2) with { AskedSeats = [2, 0] }).Should().BeNull("a Hoss asks the others all at once");
  }

  [Fact]
  public void NotStandInOnceATrickIsLedThatTheSeatHasYetToPlayTo()
  {
    var deesLead = Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 3, leader: 3, plays: []);

    View(deesLead, PushOf(BensTurn(), current: 1)).Should().BeNull("only Ana's read says which of her cards will follow");
  }

  [Fact]
  public void StandInOnceATrickIsLedForTheOneWhoSitsOut()
  {
    var shown = AnaAlone(northSouth: 1) with { CurrentSeat = 0, CurrentTrick = new TrickView(0, [], WonBy: null) };

    View(shown, PushOf(AnaAlone(northSouth: 1), current: 1), Cy)!.NextPlays.Should().BeEmpty("Cy plays no card in this hand");
  }

  // The lobby's push has no series, and the way in and out of it changes everything.

  [Fact]
  public void NeverStandInInTheLobby()
  {
    View(BensTurn() with { Stage = GameStage.Lobby }, PushOf(BensTurn())).Should().BeNull();
    View(BensTurn(), PushOf(BensTurn()) with { Stage = GameStage.Lobby }).Should().BeNull();
  }
}
