using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

/// <summary>
/// The advice for a seat's own move (docs/decisions/0010-server-sends-results.md, phase 3): the Hard bot's move from the
/// seat's <see cref="BotView"/>, with a reason code the app words.
/// </summary>
public class AdvisorShould
{
  private static readonly Seat SeatOfAnn = new(0);
  private static readonly Seat SeatOfBob = new(1);
  private static readonly Seat SeatOfCid = new(2);
  private static readonly Seat SeatOfDee = new(3);

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(2)]
  public void Advise_the_move_the_hard_bot_makes_at_every_decision_of_a_game(int seed)
  {
    var game = Given(FourBots(BotLevel.Hard, BotLevel.Hard, BotLevel.Hard, BotLevel.Hard));
    var rng = new Random(seed);
    var shuffler = new Shuffler(new Random(seed));
    var advised = 0;
    for (var moves = 0; moves < 2_000 && BotTurn.Due(game) is { } turn; moves++)
    {
      var view = BotView.For(game, turn.Seat)!;
      var draw = rng.Next();
      var move = BotBrain.Decide(view, BotLevel.Hard, new Random(draw));
      if (Advisor.For(view, BotLevel.Hard, new Random(draw)) is { } advice)
      {
        Advised(advice).Should().Be(move, "the advice is the Hard bot's move (move {0})", moves);
        advised++;
      }
      game = HossGame.Fold(game, BotMoves.Run(move, game.Players.Single(p => p.Seat == turn.Seat).Id, game, shuffler));
    }

    game.Stage.Should().Be(GameStage.Finished);
    advised.Should().BeGreaterThan(100);
  }

  [Fact]
  public void Estimate_the_bid_with_its_suit_and_about_how_many_tricks()
  {
    var advice = Advisor.For(BotView.For(After(), SeatOfCid)!, BotLevel.Hard, new Random(7))!;

    advice.Bid.Should().NotBeNull();
    advice.Trump.Should().NotBeNull();
    advice.Tricks.Should().BeInRange(0, HandScore.TricksPerHand);
  }

  [Fact]
  public void Advise_a_bid_on_mediums_judgment_when_asked_for_medium()
  {
    var view = BotView.For(After(), SeatOfCid)!;

    var advice = Advisor.For(view, BotLevel.Medium, new Random(7))!;

    advice.Bid.Should().Be(((BotMove.Bid)MediumBot.Decide(view, new Random(7))).Value);
    advice.Trump.Should().Be(HandStrength.Best(view.Hand, HandStrength.Tricks));
  }

  [Fact]
  public void Give_no_advice_on_a_deal()
  {
    Advisor.For(BotView.For(Given(ReadyToDeal), SeatOfBob)!, BotLevel.Hard, new Random(1)).Should().BeNull();
  }

  [Fact]
  public void Advise_from_the_seats_own_cards_only()
  {
    // The same table with Bob's and Dee's cards swapped: Cid cannot see either, so his advice is the same.
    var swapped = new Dictionary<Seat, IReadOnlyList<Card>>(FirstHands) { [SeatOfBob] = FirstHands[SeatOfDee], [SeatOfDee] = FirstHands[SeatOfBob] };
    var other = Given([.. ReadyToDeal, new V1.HandDealt(1, SeatOfBob, swapped)]);

    var mine = Advisor.For(BotView.For(After(), SeatOfCid)!, BotLevel.Hard, new Random(3));
    var theirs = Advisor.For(BotView.For(other, SeatOfCid)!, BotLevel.Hard, new Random(3));

    theirs.Should().Be(mine);
  }

  // ── Why: bids ─────────────────────────────────────────────────────────────────────────────────────

  [Fact]
  public void Say_the_dealer_must_bid_when_everyone_passed()
  {
    var game = After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass));

    Why(game, SeatOfBob, new BotMove.Bid(Bid.One)).Should().Be(AdviceReason.MustBid);
  }

  [Fact]
  public void Say_to_pass_when_the_other_team_went_hoss()
  {
    // After a Hoss only the caller's opponents bid (Double Hoss or pass).
    Why(After(Placed(Cid, Bid.Hoss)), SeatOfDee, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.TheyWentHoss);
    Why(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.Pass)), SeatOfBob, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.TheyWentHoss);
  }

  [Fact]
  public void Say_to_leave_the_partner_their_hoss_or_double_hoss()
  {
    Why(After(Placed(Cid, Bid.Hoss)), SeatOfAnn, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.PartnerHasTheBid);
    Why(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss)), SeatOfAnn, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.TheyWentHoss);
    Why(After(Placed(Cid, Bid.Hoss), Placed(Dee, Bid.DoubleHoss)), SeatOfBob, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.PartnerHasTheBid);
  }

  [Fact]
  public void Say_to_pass_when_the_partner_has_the_high_bid()
  {
    Why(After(Placed(Cid, Bid.Three), Placed(Dee, Bid.Pass)), SeatOfAnn, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.PartnerHasTheBid);
  }

  [Fact]
  public void Say_to_pass_a_hand_too_weak_to_bid()
  {
    Why(After(), SeatOfCid, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.TooWeak);
    Why(After(Placed(Cid, Bid.Three)), SeatOfDee, new BotMove.Bid(Bid.Pass)).Should().Be(AdviceReason.TooWeak);
  }

  [Fact]
  public void Say_the_dealers_least_bid_is_the_least_that_wins()
  {
    var game = After(Placed(Cid, Bid.Two), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass));
    var least = BotView.For(game, SeatOfBob)!.LegalBids.First(b => b is >= Bid.One and <= Bid.Six);

    Why(game, SeatOfBob, new BotMove.Bid(least)).Should().Be(AdviceReason.LeastThatWins);
    Why(game, SeatOfBob, new BotMove.Bid(Bid.Five)).Should().Be(AdviceReason.WhatYouCanMake);
  }

  [Fact]
  public void Say_a_number_is_what_the_side_can_make()
  {
    Why(After(), SeatOfCid, new BotMove.Bid(Bid.Three)).Should().Be(AdviceReason.WhatYouCanMake);
  }

  [Fact]
  public void Say_to_go_hoss_or_double_hoss()
  {
    Why(After(), SeatOfCid, new BotMove.Bid(Bid.Hoss)).Should().Be(AdviceReason.GoHoss);
    Why(After(Placed(Cid, Bid.Pass), Placed(Dee, Bid.Hoss), Placed(Ann, Bid.Pass)), SeatOfCid, new BotMove.Bid(Bid.DoubleHoss))
      .Should().Be(AdviceReason.GoDoubleHoss);
  }

  // ── Why: trump and the exchange ───────────────────────────────────────────────────────────────────

  [Fact]
  public void Say_a_trump_is_the_strongest_suit_for_a_number_and_the_best_for_a_hoss()
  {
    Why(Given(SelectingTrump), SeatOfCid, new BotMove.NameTrump(Suit.Spades)).Should().Be(AdviceReason.StrongestSuit);

    var hossed = Given([.. Bidding, Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Hoss), Placed(Bob, Bid.Pass),
      new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, SeatOfCid)]);
    Why(hossed, SeatOfAnn, new BotMove.NameTrump(Suit.Hearts)).Should().Be(AdviceReason.BestForHoss);
  }

  [Theory]
  [InlineData(PartnerCardRequest.Skip, null, AdviceReason.KeepYourHand)]
  [InlineData(PartnerCardRequest.BestOf, Suit.Spades, AdviceReason.AskBestTrump)]
  [InlineData(PartnerCardRequest.BestCard, null, AdviceReason.AskBestCard)]
  [InlineData(PartnerCardRequest.BestOf, Suit.Hearts, AdviceReason.AskSuit)]
  public void Say_what_the_ask_is(PartnerCardRequest request, Suit? suit, AdviceReason reason)
  {
    var discard = request == PartnerCardRequest.Skip ? (Card?)null : Card.Parse("9D");

    Why(Given(AnnHosses(Suit.Spades)), SeatOfAnn, new BotMove.AskPartner(request, suit, discard)).Should().Be(reason);
  }

  [Fact]
  public void Say_a_gift_is_the_best_of_what_was_asked()
  {
    var game = Given([.. AnnHosses(Suit.Spades), Asked(Ann, PartnerCardRequest.BestOf, Suit.Hearts), Discarded(Ann, "9D")]);

    Why(game, SeatOfCid, new BotMove.GiveCard(Card.Parse("KH"))).Should().Be(AdviceReason.BestOfAsked);
  }

  [Fact]
  public void Say_when_the_partner_has_none_of_what_was_asked()
  {
    // Hearts trump: JD is the left bar, so Cid (9C KC JD 9H KH JS) holds no diamond.
    var game = Given([.. AnnHosses(Suit.Hearts), Asked(Ann, PartnerCardRequest.BestOf, Suit.Diamonds), Discarded(Ann, "9D")]);

    Why(game, SeatOfCid, new BotMove.GiveCard(Card.Parse("JD"))).Should().Be(AdviceReason.NoneOfAsked);
  }

  // ── Why: play ─────────────────────────────────────────────────────────────────────────────────────

  [Fact]
  public void Say_a_card_is_the_only_one()
  {
    // Trick 6: Bob leads 10D; Cid has only 9H left.
    var game = Given([.. PlayingSpades, .. SpadesTricks(5), Played(Bob, "10D")]);

    Why(game, SeatOfCid, new BotMove.Play(Card.Parse("9H"))).Should().Be(AdviceReason.OnlyCard);
  }

  [Fact]
  public void Say_the_bidders_lead_a_trump_to_draw_trumps()
  {
    Why(Given(PlayingSpades), SeatOfCid, new BotMove.Play(Card.Parse("JS"))).Should().Be(AdviceReason.DrawTrumps);
  }

  [Fact]
  public void Say_the_other_team_leads_a_trump()
  {
    // Cid named Hearts and led 9C; Dee took it with AC and leads (10C QD 10H AH QS).
    var game = Given([.. SelectingTrump, new V1.TrumpSelected(Cid, Suit.Hearts),
      Played(Cid, "9C"), Played(Dee, "AC"), Played(Ann, "JC"), Played(Bob, "QC"), new V1.TrickWon(SeatOfDee)]);

    Why(game, SeatOfDee, new BotMove.Play(Card.Parse("AH"))).Should().Be(AdviceReason.LeadTrump);
  }

  [Fact]
  public void Say_a_lead_is_the_best_left_in_its_suit_or_not()
  {
    // Trick 3: Dee leads with 10C AC QD 10H; KC is still out, nothing beats AC.
    var game = Given([.. PlayingSpades, .. SpadesTricks(2)]);

    Why(game, SeatOfDee, new BotMove.Play(Card.Parse("AC"))).Should().Be(AdviceReason.LeadBoss);
    Why(game, SeatOfDee, new BotMove.Play(Card.Parse("10C"))).Should().Be(AdviceReason.LeadLow);
  }

  [Fact]
  public void Say_a_card_takes_the_trick_or_cannot()
  {
    // Trick 2: Cid led KH, Dee holds 10H AH.
    var game = Given([.. PlayingSpades, .. SpadesTricks(1), Played(Cid, "KH")]);

    Why(game, SeatOfDee, new BotMove.Play(Card.Parse("AH"))).Should().Be(AdviceReason.TakeIt);
    Why(game, SeatOfDee, new BotMove.Play(Card.Parse("10H"))).Should().Be(AdviceReason.CantWin);
  }

  [Fact]
  public void Say_a_trump_takes_a_trick_the_seat_cannot_follow()
  {
    // Trick 3: Dee led AC; Ann (JC 9D KD KS) has no club.
    var game = Given([.. PlayingSpades, .. SpadesTricks(2), Played(Dee, "AC")]);

    Why(game, SeatOfAnn, new BotMove.Play(Card.Parse("KS"))).Should().Be(AdviceReason.TrumpIt);
    Why(game, SeatOfAnn, new BotMove.Play(Card.Parse("9D"))).Should().Be(AdviceReason.CantWin);
  }

  [Fact]
  public void Say_the_partner_is_winning()
  {
    // Trick 4: Ann led JC (the left bar), Bob followed AS; Cid (KC JD 9H) cannot beat it.
    var game = Given([.. PlayingSpades, .. SpadesTricks(3), Played(Ann, "JC"), Played(Bob, "AS")]);

    Why(game, SeatOfCid, new BotMove.Play(Card.Parse("KC"))).Should().Be(AdviceReason.PartnerWinning);
  }

  [Fact]
  public void Say_why_to_take_the_trick_from_a_winning_partner_while_an_opponent_still_plays()
  {
    // Cid led KC, Dee followed 10C: Cid is winning. Ann has no club and trumps it with KS; Bob plays after her.
    var game = Given([.. PlayingSpades, Played(Cid, "KC"), Played(Dee, "10C")]);

    var advice = Advisor.Explain(BotView.For(game, SeatOfAnn)!, new BotMove.Play(Card.Parse("KS")));

    advice.Reason.Should().Be(AdviceReason.OvertakePartner);
    advice.NextOpponent.Should().Be(SeatOfBob, "Bob is the first opponent to play after Ann");
  }

  [Fact]
  public void Name_no_opponent_when_the_card_leaves_the_trick_to_the_partner()
  {
    var game = Given([.. PlayingSpades, Played(Cid, "KC"), Played(Dee, "10C")]);

    var advice = Advisor.Explain(BotView.For(game, SeatOfAnn)!, new BotMove.Play(Card.Parse("9D")));

    advice.Reason.Should().Be(AdviceReason.PartnerWinning);
    advice.NextOpponent.Should().BeNull();
  }

  [Fact]
  public void Say_plainly_to_take_the_trick_from_a_winning_partner_when_no_opponent_plays_after()
  {
    // Cid led JD, Dee took it with QD, Ann followed 9D: Bob plays last and may take it from Dee with AD.
    var game = Given([.. PlayingSpades, Played(Cid, "JD"), Played(Dee, "QD"), Played(Ann, "9D")]);

    var advice = Advisor.Explain(BotView.For(game, SeatOfBob)!, new BotMove.Play(Card.Parse("AD")));

    advice.Reason.Should().Be(AdviceReason.TakeIt);
    advice.NextOpponent.Should().BeNull();
  }

  [Fact]
  public void Tag_the_cards_that_would_take_the_trick_from_the_partner()
  {
    // Cid led KC, Dee followed 10C: Cid is winning. Ann (JC 9D KD JH 9S KS) has no club, so may trump it.
    var game = Given([.. PlayingSpades, Played(Cid, "KC"), Played(Dee, "10C")]);

    var advice = Advisor.For(BotView.For(game, SeatOfAnn)!, BotLevel.Hard, new Random(1))!;

    advice.BeatsPartner.Should().BeEquivalentTo(Cards("JC 9S KS"));
  }

  [Fact]
  public void Tag_no_cards_when_the_partner_is_not_winning()
  {
    var game = Given([.. PlayingSpades, .. SpadesTricks(1), Played(Cid, "KH")]);

    Advisor.For(BotView.For(game, SeatOfDee)!, BotLevel.Hard, new Random(1))!.BeatsPartner.Should().BeEmpty();
  }

  private static AdviceReason Why(HossGame game, Seat seat, BotMove move) => Advisor.Why(BotView.For(game, seat)!, move);

  /// <summary>The advice as the move it advises.</summary>
  private static BotMove Advised(Advice advice) => advice switch
  {
    { Bid: { } bid } => new BotMove.Bid(bid),
    { Ask: { } ask } => new BotMove.AskPartner(ask, advice.AskSuit, advice.Discard),
    { Card: { } card, Reason: AdviceReason.BestOfAsked or AdviceReason.NoneOfAsked } => new BotMove.GiveCard(card),
    { Card: { } card } => new BotMove.Play(card),
    { Trump: { } trump } => new BotMove.NameTrump(trump),
    _ => throw new InvalidOperationException($"advice with no move: {advice}"),
  };
}
