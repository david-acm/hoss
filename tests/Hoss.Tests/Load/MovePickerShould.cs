using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Load;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Load;

// Views as the server builds them (GameView.For over folded events): the picker reads only what a client is sent.
public class MovePickerShould
{
  private static GameResponse View(PlayerId viewer, params object[] events) => GameView.For(Given(events), viewer);

  private static IEnumerable<Move> Picks(GameResponse view, int playerId) =>
    Enumerable.Range(0, 200).Select(seed => MovePicker.Pick(view, playerId, new Random(seed))).OfType<Move>();

  [Fact]
  public void Ready_up_in_the_lobby_until_ready()
  {
    MovePicker.Pick(View(Ann, FullTable), Ann.Value, new Random(1)).Should().Be(new ReadyUp());
    MovePicker.Pick(View(Ann, [.. FullTable, Ready(1)]), Ann.Value, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Deal_only_as_the_dealer()
  {
    MovePicker.Pick(View(Bob, ReadyToDeal), Bob.Value, new Random(1)).Should().Be(new Deal());
    MovePicker.Pick(View(Ann, ReadyToDeal), Ann.Value, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Bid_only_what_the_server_lists_and_only_on_its_turn()
  {
    var view = View(Cid, Bidding);

    Picks(view, Cid.Value).Should().AllSatisfy(m => view.LegalBids.Should().Contain(((PlaceBid)m).Bid)).And.HaveCount(200);
    MovePicker.Pick(View(Dee, Bidding), Dee.Value, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Bid_what_its_hand_and_a_partner_are_worth()
  {
    // Cid (9C KC JD 9H KH JS) bids first: the highest legal bid up to its own tricks plus one for its partner.
    var view = View(Cid, Bidding);
    var hand = view.Hand;
    var worth = (int)Math.Floor(Enum.GetValues<Suit>().Max(suit => HandStrength.Tricks(hand, suit)) + MovePicker.PartnerTricks);
    var expected = view.LegalBids.Where(b => b is not (Bid.Pass or Bid.Hoss or Bid.DoubleHoss) && (int)b <= worth).DefaultIfEmpty(Bid.Pass).Max();

    Picks(view, Cid.Value).Select(m => ((PlaceBid)m).Bid).Distinct().Should().Equal(expected);
  }

  [Fact]
  public void Pass_rather_than_overbid()
  {
    // Cid passed; Dee (10C AC QD 10H AH QS) bids next: never above what its hand and a partner are worth.
    var view = View(Dee, [.. Bidding, Placed(Cid, Bid.Pass)]);
    var worth = (int)Math.Floor(Enum.GetValues<Suit>().Max(suit => HandStrength.Tricks(view.Hand, suit)) + MovePicker.PartnerTricks);

    var bid = ((PlaceBid)MovePicker.Pick(view, Dee.Value, new Random(1))!).Bid;

    (bid == Bid.Pass || (int)bid <= worth).Should().BeTrue();
  }

  [Fact]
  public void Name_the_suit_its_hand_is_best_at_when_it_won_the_bidding()
  {
    var view = View(Cid, SelectingTrump);

    Picks(view, Cid.Value).Select(m => ((NameTrump)m).Suit).Distinct()
      .Should().Equal(HandStrength.Best(view.Hand, HandStrength.Tricks));
    MovePicker.Pick(View(Ann, SelectingTrump), Ann.Value, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Skip_or_ask_with_a_card_of_its_hand_when_going_alone()
  {
    var view = View(Ann, AnnHosses(Suit.Spades));

    var asks = Picks(view, Ann.Value).Cast<AskPartner>().ToList();

    asks.Should().Contain(a => a.Ask.Request == PartnerCardRequest.Skip && a.Discard == null);
    asks.Where(a => a.Ask.Request != PartnerCardRequest.Skip).Should().NotBeEmpty()
      .And.AllSatisfy(a => view.Hand.Should().Contain(a.Discard!));
    MovePicker.Pick(View(Cid, AnnHosses(Suit.Spades)), Cid.Value, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Give_a_card_of_its_hand_as_the_partner_sitting_out()
  {
    var view = View(Cid, [.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestOf, Suit.Hearts), Discarded(Ann, "9D")]);

    Picks(view, Cid.Value).Should().AllSatisfy(m => view.Hand.Should().Contain(((GiveCard)m).Card)).And.HaveCount(200);
  }

  [Fact]
  public void Play_only_a_legal_card_on_its_turn()
  {
    // Cid led JS (trump): Dee must follow with QS, her only spade.
    var view = View(Dee, [.. PlayingSpades, Played(Cid, "JS")]);

    Picks(view, Dee.Value).Should().AllBeEquivalentTo(new PlayCard(Card.Parse("QS")));
    MovePicker.Pick(View(Ann, [.. PlayingSpades, Played(Cid, "JS")]), Ann.Value, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Lead_its_strongest_card() =>
    MovePicker.Pick(View(Cid, PlayingSpades), Cid.Value, new Random(1)).Should().Be(new PlayCard(Card.Parse("JS")));

  [Fact]
  public void Take_the_trick_from_an_opponent_with_its_weakest_card_that_can()
  {
    // Cid led KH: Dee (10H AH to follow) takes it with AH.
    MovePicker.Pick(View(Dee, [.. PlayingSpades, .. SpadesTricks(1), Played(Cid, "KH")]), Dee.Value, new Random(1))
      .Should().Be(new PlayCard(Card.Parse("AH")));
    // Dee led AC: Ann, out of clubs, trumps it with KS rather than her left bar (JC).
    MovePicker.Pick(View(Ann, [.. PlayingSpades, .. SpadesTricks(2), Played(Dee, "AC")]), Ann.Value, new Random(1))
      .Should().Be(new PlayCard(Card.Parse("KS")));
  }

  [Fact]
  public void Play_its_weakest_card_when_its_partner_is_winning() =>
    // Ann's KS is winning the clubs trick: Cid follows with 9C, not KC.
    MovePicker.Pick(View(Cid, [.. PlayingSpades, .. SpadesTricks(2), Played(Dee, "AC"), Played(Ann, "KS"), Played(Bob, "QC")]), Cid.Value, new Random(1))
      .Should().Be(new PlayCard(Card.Parse("9C")));

  [Fact]
  public void Make_no_move_once_the_game_is_over_or_for_someone_not_seated()
  {
    MovePicker.Pick(View(Ann, ReadyToDeal) with { Stage = GameStage.Finished }, Ann.Value, new Random(1)).Should().BeNull();
    MovePicker.Pick(View(Ann, FullTable), 99, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Close_each_hand_summary_once()
  {
    var scored = View(Ann, ReadyToDeal) with
    {
      HandNumber = 1,
      LastHand = new HandResultView(1, new BidView(3, 2, Bid.One), Team.NorthSouth, Suit.Spades, null, 1, new TricksView(3, 3)),
    };

    MovePicker.SummaryToDismiss(scored, Ann.Value, lastDismissed: null).Should().Be(1);
    MovePicker.SummaryToDismiss(scored, Ann.Value, lastDismissed: 1).Should().BeNull();
    MovePicker.SummaryToDismiss(View(Ann, ReadyToDeal), Ann.Value, lastDismissed: null).Should().BeNull();
    MovePicker.SummaryToDismiss(scored with { Stage = GameStage.Bidding }, Ann.Value, lastDismissed: null).Should().BeNull();
  }
}
