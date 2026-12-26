using Hoss.Domain;
using Hoss.Domain.Bots;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain.Bots;

/// <summary>
/// The Hard strategy, one view at a time. Like <see cref="MediumBotShould"/>, the bot sits in seat 2 (NorthSouth): its
/// partner is seat 0, the opponents seats 1 and 3, and seat 1 deals unless a test says otherwise. Hard guesses the hidden
/// cards with its random source, so each test fixes the seed; the cases are ones where any sensible guess agrees.
/// </summary>
public class HardBotShould
{
  private static readonly Seat Me = new(2);
  private static readonly Seat Partner = new(0);
  private static readonly Seat Left = new(3);    // plays after me
  private static readonly Seat Right = new(1);   // plays before me

  private static BotMove Decide(BotView view, int seed = 1) => HardBot.Decide(view, new Random(seed));

  private static PlacedBid By(Seat seat, Bid bid) => new(new PlayerId(seat.Number + 1), seat, bid);

  private static BotView Bidding(string hand, Seat? dealer = null, params PlacedBid[] earlier) =>
    new(Me, BotDecision.Bid, Cards(hand)) { Dealer = dealer ?? Right, Bids = earlier };

  private static Bid BidFor(BotView view) => Decide(view).Should().BeOfType<BotMove.Bid>().Which.Value;

  // ── Bidding ─────────────────────────────────────────────────────────────────────────────────────────

  [Fact]
  public void Go_hoss_with_a_hand_that_takes_every_trick() =>
    BidFor(Bidding("JS JC AS KS QS AH")).Should().Be(Bid.Hoss);

  [Fact]
  public void Bid_a_fair_hand_without_going_hoss() =>
    BidFor(Bidding("JS AS 10S AH KC 9D")).Should().BeOneOf(Bid.One, Bid.Two, Bid.Three, Bid.Four);

  [Fact]
  public void Bid_at_least_as_high_with_a_stronger_hand() =>
    ((int)BidFor(Bidding("JS JC AS 10S AH 9D"))).Should().BeGreaterThanOrEqualTo((int)BidFor(Bidding("JS 9S 10H AH KC 9D")));

  [Fact]
  public void Pass_a_hand_with_nothing_in_it_over_an_opponents_high_bid() =>
    BidFor(Bidding("9C 10D 9H 10S QC 9D", Partner, By(Right, Bid.Three))).Should().Be(Bid.Pass);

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
  public void Overcall_an_opponents_hoss_with_double_hoss_as_the_dealer_with_a_hand_that_takes_every_trick() =>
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

  /// <summary>
  /// A made bid scores the tricks taken whatever was bid, so a higher opening only adds the risk of a set: Hard opens above
  /// the least only when three times in four sure to make it. This hand is not that sure of Four (at 60% it opened Four).
  /// </summary>
  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  public void Open_no_higher_than_it_is_three_quarters_sure_to_make(int seed) =>
    ((BotMove.Bid)Decide(Bidding("QH JC JD AS KH QC"), seed)).Value.Should().Be(Bid.Three);

  /// <summary>
  /// With guesses that ignore the bids, this hand overcalls an opponent's Four with Five. Read as a strong hand, the Four
  /// leaves too little for Hard's side, and it lets the Four stand.
  /// </summary>
  [Theory]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  public void Read_an_opponents_bid_as_a_strong_hand_and_not_overcall_it_on_hope(int seed) =>
    ((BotMove.Bid)Decide(Bidding("JD 9C AS JS JC JH", Partner, By(Right, Bid.Four)), seed)).Value.Should().Be(Bid.Pass);

  [Fact]
  public void Never_make_an_illegal_bid()
  {
    BotView[] views =
    [
      Bidding("JS JC AS KS AH 9D", Left, By(Partner, Bid.Pass), By(Right, Bid.Six)),
      Bidding("9C 10D 9H 10S QC 9D", Me, By(Left, Bid.Pass), By(Partner, Bid.Pass), By(Right, Bid.Pass)),
      Bidding("JS JC AS KS QS AH", Me, By(Left, Bid.Hoss)),
      Bidding("JS AS 10S AH KC 9D", Left, By(Partner, Bid.Pass), By(Right, Bid.Five)),
    ];

    foreach (var view in views)
      view.LegalBids.Should().Contain(BidFor(view));
  }

  // ── Trump ───────────────────────────────────────────────────────────────────────────────────────────

  private static BotView Naming(string hand, Bid bid = Bid.Two) =>
    new(Me, BotDecision.NameTrump, Cards(hand)) { WinningBid = By(Me, bid) };

  [Fact]
  public void Name_the_suit_its_hand_is_strongest_in() =>
    Decide(Naming("JH 9H AH KH JD 9C")).Should().Be(new BotMove.NameTrump(Suit.Hearts));

  [Fact]
  public void Count_the_left_bar_when_naming_trump() =>
    Decide(Naming("JC 9S 10S AH KH 9D")).Should().Be(new BotMove.NameTrump(Suit.Spades));

  [Fact]
  public void Name_the_suit_that_takes_every_trick_when_going_alone() =>
    Decide(Naming("JD JH AD KD QD AC", Bid.Hoss)).Should().Be(new BotMove.NameTrump(Suit.Diamonds));

  // ── Hoss exchange ───────────────────────────────────────────────────────────────────────────────────

  private static BotView Asking(string hand, Seat? dealer = null, params PlacedBid[] bids) =>
    new(Me, BotDecision.AskPartner, Cards(hand))
    {
      Dealer = dealer ?? Right,
      Bids = bids,
      Trump = Suit.Spades,
      LoneSeat = Me,
      SittingOut = Partner,
      WinningBid = bids.LastOrDefault(b => b.Seat == Me) ?? By(Me, Bid.Hoss),
    };

  [Fact]
  public void Skip_the_exchange_with_a_hand_that_cannot_lose_a_trick() =>
    Decide(Asking("JS JC AS KS AH AD")).Should().Be(new BotMove.AskPartner(PartnerCardRequest.Skip, null, null));

  [Fact]
  public void Ask_for_the_best_trump_and_discard_its_loser_when_missing_a_high_trump() =>
    Decide(Asking("JS AS KS QS AH 9D")).Should().Be(new BotMove.AskPartner(PartnerCardRequest.BestOf, Suit.Spades, Card.Parse("9D")));

  /// <summary>
  /// The exchange guesses must fit the bids made before the lone player went Hoss: when an opponent bid high and the
  /// partner passed, the hidden cards are not distributed uniformly, so the chosen ask/discard must respond to the auction
  /// rather than ignoring <see cref="BotView.Bids"/>.
  /// </summary>
  [Fact]
  public void Read_the_auction_when_choosing_the_hoss_exchange()
  {
    var blind = Asking("JS JC AS KS QH 9D");
    var withBids = Asking("JS JC AS KS QH 9D", Me, By(Left, Bid.Five), By(Partner, Bid.Pass), By(Right, Bid.Pass), By(Me, Bid.Hoss));

    var diffs = Enumerable.Range(1, 20).Count(seed => Decide(withBids, seed) != Decide(blind, seed));

    diffs.Should().BePositive("fitting the 40 exchange deals to the auction should change borderline exchange choices");
  }

  [Fact]
  public void Handle_every_hoss_auction_shape_when_asking_its_partner()
  {
    BotView[] views =
    [
      Asking("JS JC AS KS AH KD"),
      Asking("JS JC AS KS AH KD", Right, By(Me, Bid.Hoss), By(Left, Bid.Pass), By(Partner, Bid.Pass), By(Right, Bid.Pass)),
      Asking("JS JC AS KS AH KD", Me, By(Left, Bid.Hoss), By(Partner, Bid.Pass), By(Right, Bid.Pass), By(Me, Bid.DoubleHoss)),
      Asking("JS JC AS KS AH KD", Left, By(Partner, Bid.Four), By(Right, Bid.Pass), By(Me, Bid.Hoss)),
    ];

    foreach (var view in views)
    {
      var move = Decide(view, seed: 7).Should().BeOfType<BotMove.AskPartner>().Subject;
      Decide(view, seed: 7).Should().Be(move, "the same seed must give the same exchange move");
      if (move.Request == PartnerCardRequest.Skip)
      {
        move.Suit.Should().BeNull();
        move.Discard.Should().BeNull();
      }
      else
      {
        move.Discard.Should().NotBeNull();
        view.Hand.Should().Contain(move.Discard!);
      }
    }
  }

  private static BotView Giving(string hand, PartnerCardRequest request, Suit? suit = null) =>
    new(Partner, BotDecision.GiveCard, Cards(hand))
    {
      Trump = Suit.Spades, LoneSeat = Me, SittingOut = Partner, PartnerAsk = new PartnerAsk(request, suit),
    };

  [Fact]
  public void Give_the_best_card_of_the_asked_suit_counting_the_left_bar() =>
    Decide(Giving("AS JC AH 9D 10C KD", PartnerCardRequest.BestOf, Suit.Spades)).Should().Be(new BotMove.GiveCard(Card.Parse("JC")));

  [Fact]
  public void Give_its_best_card_when_it_holds_none_of_the_asked_suit() =>
    Decide(Giving("AH 9D 10C KD QH 9C", PartnerCardRequest.BestOf, Suit.Spades)).Should().Be(new BotMove.GiveCard(Card.Parse("AH")));

  // ── Play ────────────────────────────────────────────────────────────────────────────────────────────

  /// <summary>
  /// Seat 2 to play with Spades trump, after <paramref name="taken"/> (each trick's leader and cards, the winner
  /// last-but-not-least as given) and the trick in progress <paramref name="before"/>. Card counts follow from them.
  /// </summary>
  private static BotView Playing(string hand, Seat bidder, (Seat Leader, string Cards, Seat Winner)[]? taken = null, params (Seat Seat, string Card)[] before)
  {
    var mine = Cards(hand);
    var leader = before.Length > 0 ? before[0].Seat : Me;
    var trick = before.Aggregate(Trick.Start(leader, Suit.Spades, ActiveSeats.Everyone), (t, p) => t.With(p.Seat, Card.Parse(p.Card)));
    var tricks = (taken ?? []).Select(t =>
    {
      var cards = Cards(t.Cards);
      return new TakenTrick(t.Leader, [.. cards.Select((c, i) => new Play(new Seat((t.Leader.Number + i) % Seat.Count), c))], t.Winner);
    }).ToList();
    return new BotView(Me, BotDecision.Play, mine)
    {
      Trump = Suit.Spades, WinningBid = By(bidder, Bid.Two), Trick = trick, TricksTaken = tricks,
      CardCounts = Seat.All.ToDictionary(s => s, s => s == Me ? mine.Count : mine.Count - (trick.Plays.Any(p => p.Seat == s) ? 1 : 0)),
    };
  }

  private static Card PlayFor(BotView view, int seed = 1) => Decide(view, seed).Should().BeOfType<BotMove.Play>().Which.Card;

  [Fact]
  public void Not_overtake_its_partner_who_has_won_the_trick() =>
    PlayFor(Playing("KH QH AS 10C", Partner, null, (Left, "10H"), (Partner, "AH"), (Right, "9H"))).Should().Be(Card.Parse("QH"));

  [Fact]
  public void Win_the_trick_with_its_cheapest_winner_when_it_plays_last() =>
    PlayFor(Playing("AH KH 9S 10C", Me, null, (Left, "10H"), (Partner, "9C"), (Right, "QH"))).Should().Be(Card.Parse("KH"));

  [Fact]
  public void Throw_its_lowest_card_when_it_cannot_win() =>
    PlayFor(Playing("KH 9H QH", Right, null, (Right, "AH"))).Should().Be(Card.Parse("9H"));

  /// <summary>Every trump and the ace of hearts are gone, so the king of hearts is the best card left in its suit.</summary>
  [Fact]
  public void Count_the_cards_played_and_cash_a_king_whose_ace_is_gone() =>
    PlayFor(Playing("KH 9C 10D", Me,
    [
      (Me, "JS QS 9S AH", Me),
      (Me, "JC AS 10S KS", Me),
      (Me, "QH 9D 9H 10H", Me),
    ])).Should().Be(Card.Parse("KH"));

  [Fact]
  public void Only_ever_play_a_legal_card()
  {
    BotView[] views =
    [
      Playing("KH QH AS 10C", Partner, null, (Left, "10H"), (Partner, "AH"), (Right, "9H")),
      Playing("9S 10C AD QC", Right, null, (Right, "AH")),
      Playing("JC 9C KD", Right, null, (Right, "9S")),
      Playing("AH KH 9S 10C AD QC", Me),
    ];

    foreach (var view in views)
      view.LegalPlays.Should().Contain(PlayFor(view));
  }

  [Fact]
  public void Decide_the_same_way_for_the_same_seed()
  {
    var view = Playing("AH KH 9S 10C AD QC", Me);

    Enumerable.Range(0, 5).Select(_ => PlayFor(view, seed: 42)).Distinct().Should().ContainSingle();
  }

  [Fact]
  public void Deal_when_it_is_the_dealer() =>
    Decide(new BotView(Right, BotDecision.Deal, [])).Should().Be(new BotMove.Deal());
}
