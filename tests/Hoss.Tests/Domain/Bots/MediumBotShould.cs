using Hoss.Domain;
using Hoss.Domain.Bots;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain.Bots;

/// <summary>
/// The Medium heuristics, one view at a time. The bot sits in seat 2 (NorthSouth): its partner is seat 0,
/// the opponents seats 1 and 3. Seat 1 deals unless a test says otherwise, so seat 2 bids first.
/// </summary>
public class MediumBotShould
{
  private static readonly Seat Me = new(2);
  private static readonly Seat Partner = new(0);
  private static readonly Seat Left = new(3);    // plays after me
  private static readonly Seat Right = new(1);   // plays before me

  private static BotMove Decide(BotView view) => MediumBot.Decide(view, new Random(1));

  private static PlacedBid By(Seat seat, Bid bid) => new(new PlayerId(seat.Number + 1), seat, bid);

  private static BotView Bidding(string hand, Seat? dealer = null, params PlacedBid[] earlier) =>
    new(Me, BotDecision.Bid, Cards(hand)) { Dealer = dealer ?? Right, Bids = earlier };

  private static Bid BidFor(BotView view) => Decide(view).Should().BeOfType<BotMove.Bid>().Which.Value;

  // ── Bidding ─────────────────────────────────────────────────────────────────────────────────────────

  [Fact]
  public void Go_hoss_with_both_bars_the_trump_ace_and_king() =>
    BidFor(Bidding("JS JC AS KS AH 9D")).Should().Be(Bid.Hoss);

  [Fact]
  public void Bid_a_few_tricks_with_a_fair_hand_but_not_go_hoss() =>
    BidFor(Bidding("JS AS 10S AH KC 9D")).Should().BeOneOf(Bid.Two, Bid.Three, Bid.Four);

  [Fact]
  public void Bid_more_with_a_stronger_hand() =>
    ((int)BidFor(Bidding("JS JC AS 10S AH 9D"))).Should().BeGreaterThan((int)BidFor(Bidding("JS 9S 10H AH KC 9D")));

  [Fact]
  public void Pass_a_weak_hand_over_an_opponents_high_bid() =>
    BidFor(Bidding("9C 10D 9H 10S QC 9D", Partner, By(Right, Bid.Three)))
      .Should().Be(Bid.Pass);

  [Fact]
  public void Not_outbid_its_partner_with_an_ordinary_hand() =>
    BidFor(Bidding("JS AS 10S AH KC 9D", Left, By(Partner, Bid.Two), By(Right, Bid.Pass)))
      .Should().Be(Bid.Pass);

  [Fact]
  public void Bid_the_least_that_wins_as_the_dealer() =>
    BidFor(Bidding("JS AS 10S AH KC 9D", Me, By(Left, Bid.One), By(Partner, Bid.Pass), By(Right, Bid.Pass)))
      .Should().Be(Bid.Two);

  [Fact]
  public void Bid_one_when_stuck_as_the_dealer_with_a_weak_hand() =>
    BidFor(Bidding("9C 10D 9H 10S QC 9D", Me, By(Left, Bid.Pass), By(Partner, Bid.Pass), By(Right, Bid.Pass)))
      .Should().Be(Bid.One);

  [Fact]
  public void Let_an_opponents_hoss_stand_as_the_dealer_with_an_ordinary_hand() =>
    BidFor(Bidding("JS AS 10S AH KC 9D", Me, By(Left, Bid.Hoss)))
      .Should().Be(Bid.Pass);

  [Fact]
  public void Overcall_an_opponents_hoss_with_double_hoss_as_the_dealer_with_a_very_strong_hand() =>
    BidFor(Bidding("JS JC AS KS QS AH", Me, By(Left, Bid.Hoss)))
      .Should().Be(Bid.DoubleHoss);

  [Fact]
  public void Not_take_over_its_partners_hoss_or_double_hoss()
  {
    BidFor(Bidding("JS JC AS KS QS AH", Me, By(Left, Bid.Hoss), By(Partner, Bid.DoubleHoss))).Should().Be(Bid.Pass);
    BidFor(Bidding("JS JC AS KS QS AH", Me, By(Partner, Bid.Hoss))).Should().Be(Bid.Pass);
  }

  [Fact]
  public void Win_the_bidding_back_from_the_other_team_after_its_partners_hoss() =>
    BidFor(Bidding("JS JC AS KS QS AH", Me, By(Partner, Bid.Hoss), By(Right, Bid.DoubleHoss)))
      .Should().Be(Bid.DoubleHoss);

  [Fact]
  public void Overcall_an_opponents_hoss_when_it_does_not_deal_and_has_already_bid() =>
    BidFor(Bidding("JS JC AS KS QS AH", Right, By(Me, Bid.Five), By(Left, Bid.Pass), By(Partner, Bid.Pass), By(Right, Bid.Hoss)))
      .Should().Be(Bid.DoubleHoss);

  [Fact]
  public void Never_make_an_illegal_bid()
  {
    BotView[] views =
    [
      Bidding("JS JC AS KS AH 9D", Left, By(Partner, Bid.Pass), By(Right, Bid.Six)),
      Bidding("9C 10D 9H 10S QC 9D", Me, By(Left, Bid.Pass), By(Partner, Bid.Pass), By(Right, Bid.Pass)),
      Bidding("JS JC AS KS QS AH", Me, By(Left, Bid.Hoss)),
    ];

    foreach (var view in views)
      view.LegalBids.Should().Contain(BidFor(view));
  }

  // ── Trump ───────────────────────────────────────────────────────────────────────────────────────────

  [Fact]
  public void Name_the_suit_its_hand_is_strongest_in() =>
    Decide(new BotView(Me, BotDecision.NameTrump, Cards("JH 9H AH KH JD 9C"))).Should().Be(new BotMove.NameTrump(Suit.Hearts));

  [Fact]
  public void Count_the_left_bar_when_naming_trump() =>
    Decide(new BotView(Me, BotDecision.NameTrump, Cards("JC 9S 10S AH KH 9D"))).Should().Be(new BotMove.NameTrump(Suit.Spades));

  // ── Hoss exchange ───────────────────────────────────────────────────────────────────────────────────

  private static BotView Asking(string hand) =>
    new(Me, BotDecision.AskPartner, Cards(hand)) { Trump = Suit.Spades, LoneSeat = Me, SittingOut = Partner };

  [Fact]
  public void Skip_the_exchange_with_a_hand_that_cannot_lose_a_trick() =>
    Decide(Asking("JS JC AS KS AH AD")).Should().Be(new BotMove.AskPartner(PartnerCardRequest.Skip, null, null));

  [Fact]
  public void Ask_for_the_best_trump_and_discard_its_weakest_card_when_missing_a_high_trump() =>
    Decide(Asking("JS AS KS QS AH 9D")).Should().Be(new BotMove.AskPartner(PartnerCardRequest.BestOf, Suit.Spades, Card.Parse("9D")));

  [Fact]
  public void Ask_for_the_best_card_and_discard_its_side_loser_when_its_trumps_are_solid() =>
    Decide(Asking("JS JC AS KS AH 9D")).Should().Be(new BotMove.AskPartner(PartnerCardRequest.BestCard, null, Card.Parse("9D")));

  private static BotView Giving(string hand, PartnerCardRequest request, Suit? suit = null) =>
    new(Partner, BotDecision.GiveCard, Cards(hand))
    {
      Trump = Suit.Spades, LoneSeat = Me, SittingOut = Partner, PartnerAsk = new PartnerAsk(request, suit),
    };

  [Fact]
  public void Give_the_best_card_of_the_asked_suit_counting_the_left_bar() =>
    Decide(Giving("AS JC AH 9D 10C KD", PartnerCardRequest.BestOf, Suit.Spades)).Should().Be(new BotMove.GiveCard(Card.Parse("JC")));

  [Fact]
  public void Give_its_best_card_when_asked_for_it() =>
    Decide(Giving("10S AH 9D 10C KD QH", PartnerCardRequest.BestCard)).Should().Be(new BotMove.GiveCard(Card.Parse("10S")));

  [Fact]
  public void Give_its_best_card_when_it_holds_none_of_the_asked_suit() =>
    Decide(Giving("AH 9D 10C KD QH 9C", PartnerCardRequest.BestOf, Suit.Spades)).Should().Be(new BotMove.GiveCard(Card.Parse("AH")));

  // ── Play ────────────────────────────────────────────────────────────────────────────────────────────

  /// <summary>Seat 2 to play to a trick with Spades trump; <paramref name="before"/> are the cards already played (seat, card).</summary>
  private static BotView Playing(string hand, Seat bidder, params (Seat Seat, string Card)[] before)
  {
    var leader = before.Length > 0 ? before[0].Seat : Me;
    var trick = before.Aggregate(Trick.Start(leader, Suit.Spades, ActiveSeats.Everyone), (t, p) => t.With(p.Seat, Card.Parse(p.Card)));
    return new BotView(Me, BotDecision.Play, Cards(hand))
    {
      Trump = Suit.Spades, WinningBid = By(bidder, Bid.Two), Trick = trick,
    };
  }

  private static Card PlayFor(BotView view) => Decide(view).Should().BeOfType<BotMove.Play>().Which.Card;

  [Fact]
  public void Lead_its_top_trump_to_draw_trumps_when_its_side_made_the_bid() =>
    PlayFor(Playing("9H JS 10C AS AD 9S", bidder: Partner)).Should().Be(Card.Parse("JS"));

  [Fact]
  public void Lead_a_side_ace_rather_than_a_trump_when_defending() =>
    PlayFor(Playing("9H JS 10C AD 9S QC", bidder: Right)).Should().Be(Card.Parse("AD"));

  [Fact]
  public void Not_overtake_its_partner_who_is_winning_the_trick() =>
    PlayFor(Playing("KH 9H AS 10C", Partner, (Partner, "AH"), (Right, "10H"))).Should().Be(Card.Parse("9H"));

  [Fact]
  public void Not_trump_its_partners_winning_card_when_void() =>
    PlayFor(Playing("9S 10C AD QC", Partner, (Partner, "AH"), (Right, "10H"))).Should().Be(Card.Parse("10C"));

  [Fact]
  public void Win_with_the_lowest_card_that_takes_the_trick() =>
    PlayFor(Playing("AH KH QH 9C", Right, (Right, "10H"))).Should().Be(Card.Parse("QH"));

  [Fact]
  public void Trump_with_its_lowest_trump_when_void_in_the_led_suit() =>
    PlayFor(Playing("AS 9S 10C QD", Right, (Right, "AH"))).Should().Be(Card.Parse("9S"));

  [Fact]
  public void Throw_its_lowest_card_when_it_cannot_win() =>
    PlayFor(Playing("KH 9H QH", Right, (Right, "AH"))).Should().Be(Card.Parse("9H"));

  [Fact]
  public void Throw_its_lowest_side_card_rather_than_a_losing_trump() =>
    PlayFor(Playing("QS 9C AD", Right, (Partner, "10H"), (Right, "JS"))).Should().Be(Card.Parse("9C"));

  [Fact]
  public void Deal_when_it_is_the_dealer() =>
    Decide(new BotView(Right, BotDecision.Deal, [])).Should().Be(new BotMove.Deal());
}
