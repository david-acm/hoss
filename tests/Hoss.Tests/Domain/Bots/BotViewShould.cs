using Hoss.Domain;
using Hoss.Domain.Bots;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain.Bots;

public class BotViewShould
{
  /// <summary>Ann hosses in Spades, asks for the best card discarding 9D, Cid gives KH, Dee leads 10C: Ann to play.</summary>
  private static readonly object[] AnnPlaysAfterTheExchange =
  [
    .. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), Discarded(Ann, "9D"), Gave(Cid, "KH"), Played(Dee, "10C"),
  ];

  [Fact]
  public void Show_the_seat_its_own_cards_and_only_a_count_for_the_others()
  {
    var view = BotView.For(Given(Bidding), new Seat(2))!;

    view.Hand.Should().Equal(FirstHands[new Seat(2)]);
    view.CardCounts.Should().Equal(Seat.All.ToDictionary(s => s, _ => 6));
  }

  [Fact]
  public void Give_no_view_to_a_seat_whose_move_it_is_not() =>
    BotView.For(Given(Bidding), new Seat(0)).Should().BeNull();

  public static TheoryData<string, int, BotDecision> Decisions => new()
  {
    { nameof(ReadyToDeal), 1, BotDecision.Deal },
    { nameof(Bidding), 2, BotDecision.Bid },
    { nameof(SelectingTrump), 2, BotDecision.NameTrump },
    { nameof(AnnHosses), 0, BotDecision.AskPartner },
    { "PartnerAsked", 2, BotDecision.GiveCard },
    { nameof(PlayingSpades), 2, BotDecision.Play },
  };

  private static object[] Arranged(string name) => name switch
  {
    nameof(ReadyToDeal) => ReadyToDeal,
    nameof(Bidding) => Bidding,
    nameof(SelectingTrump) => SelectingTrump,
    nameof(AnnHosses) => AnnHosses(Suit.Spades),
    "PartnerAsked" => [.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestCard), Discarded(Ann, "9D")],
    nameof(PlayingSpades) => PlayingSpades,
    _ => throw new ArgumentOutOfRangeException(nameof(name)),
  };

  [Theory]
  [MemberData(nameof(Decisions))]
  public void Name_the_decision_the_seat_to_move_has(string arranged, int seat, BotDecision decision) =>
    BotView.DecisionFor(Given(Arranged(arranged)), new Seat(seat)).Should().Be(decision);

  [Fact]
  public void Have_no_decision_in_the_lobby() =>
    BotView.DecisionFor(Given(FullTable), new Seat(0)).Should().BeNull();

  [Fact]
  public void Have_no_decision_once_the_game_is_won() =>
    BotView.DecisionFor(
      Given([.. AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, 12, new GameScore(31, 0)), new V1.GameWon(Team.NorthSouth)]),
      new Seat(0)).Should().BeNull();

  [Fact]
  public void Offer_a_stuck_dealer_every_bid_but_pass() =>
    BotView.For(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass)), new Seat(1))!
      .LegalBids.Should().Equal(BidRules.Legal(isDealer: true, [Bid.Pass, Bid.Pass, Bid.Pass])).And.NotContain(Bid.Pass);

  [Fact]
  public void Offer_only_the_cards_that_follow_the_led_suit() =>
    BotView.For(Given([.. PlayingSpades, Played(Cid, "JS")]), new Seat(3))!.LegalPlays.Should().Equal(Card.Parse("QS"));

  [Fact]
  public void Show_the_lone_player_the_card_their_partner_gave()
  {
    var view = BotView.For(Given(AnnPlaysAfterTheExchange), new Seat(0))!;

    view.ReceivedCard.Should().Be(Card.Parse("KH"));
    view.Hand.Should().Contain(Card.Parse("KH")).And.NotContain(Card.Parse("9D"));
  }

  [Fact]
  public void Hide_the_given_card_from_the_defenders() =>
    BotView.For(Given(AnnPlaysAfterTheExchange.SkipLast(1).ToArray()), new Seat(3))!.ReceivedCard.Should().BeNull();

  [Fact]
  public void Show_the_public_state_of_the_hand()
  {
    var view = BotView.For(Given([.. PlayingSpades, Played(Cid, "JS")]), new Seat(3))!;

    view.Trump.Should().Be(Suit.Spades);
    view.Dealer.Should().Be(new Seat(1));
    view.WinningBid.Should().Be(new PlacedBid(Cid, new Seat(2), Bid.One));
    view.Trick!.Plays.Should().Equal(new Play(new Seat(2), Card.Parse("JS")));
    view.Bids.Should().HaveCount(4);
  }
}
