using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The LEARN TO PLAY coach, step by step through one hand: which step fits the table's moment, worded from what actually
/// happened (the deal is random), what it points at (the server's advice for the bid, trump or card, worded from its
/// reason code: anything legal still plays), and how it moves on: an info step on GOT IT or NEXT, an action step when the move is made, any step once its
/// moment has passed. Ana (seat 0) is the learner; Cy across is her partner, Ben and Dee the other team.
/// </summary>
public class CoachShould
{
  private const int Ana = 1;

  private static readonly HashSet<CoachTip> None = [];

  private static HashSet<CoachTip> Seen(params CoachTip[] tips) => [.. tips];

  private static HashSet<CoachTip> AllBut(CoachTip tip) => [.. Enum.GetValues<CoachTip>().Where(t => t != tip)];

  private static TableView View(GameResponse game) => TableView.For(game, Ana);

  private static CoachLine? Next(GameResponse game, IReadOnlySet<CoachTip> seen) => Coach.Next(View(game), seen);

  private static string S(Suit suit) => CardText.Symbol(suit);

  private static IReadOnlySet<Card> One(string card) => new HashSet<Card> { Card.Parse(card) };

  /// <summary>The table as the server sends it to a read that asked for advice (the lesson always does).</summary>
  private static GameResponse Advised(GameResponse game, Advice advice) => game with { Advice = advice };

  private static GameResponse FirstTrick(string[] hand, int current = 1, int leader = 1, (int Seat, string Card)[]? plays = null, Suit trump = Suit.Hearts) =>
    Playing(hand, current, leader, plays ?? [], trump) with { TricksTaken = new TricksView(0, 0), LastTrick = null };

  // ---- Before the first deal: the seats, then the learner's DEAL ----

  [Fact]
  public void Introduce_the_partner_and_the_other_team_before_the_first_deal()
  {
    var line = Next(Dealt(GameStage.ReadyToDeal, dealer: 0), None)!;

    line.Tip.Should().Be(CoachTip.Seats);
    line.Title.Should().Be("YOUR TABLE");
    line.Text.Should().Be("Cy sits across from you: your partner. Ben and Dee are the other team.");
    line.Note.Should().Be("You deal first.");
    line.Focus!.Seats.Should().BeTrue();
    line.Button.Should().Be("GOT IT");
    line.HoldsBots.Should().BeFalse("nothing moves before the learner deals");
  }

  [Fact]
  public void Point_at_deal_once_the_table_is_introduced()
  {
    var line = Next(Dealt(GameStage.ReadyToDeal, dealer: 0), Seen(CoachTip.Seats))!;

    line.Tip.Should().Be(CoachTip.Deal);
    line.Text.Should().Be("You deal this hand: tap DEAL to give everyone 6 cards.");
    line.OnMove.Should().BeTrue();
    line.Button.Should().BeNull("an action step moves on when the move is made");
    line.Focus!.Deal.Should().BeTrue();
  }

  [Fact]
  public void Leave_deal_out_when_someone_else_deals()
  {
    Next(Dealt(GameStage.ReadyToDeal, dealer: 1), Seen(CoachTip.Seats)).Should().BeNull();
  }

  [Fact]
  public void Leave_the_seats_once_the_first_hand_is_dealt()
  {
    Coach.Fits(CoachTip.Seats, View(Bidding(dealer: 0, current: 1)), None).Should().BeFalse();
  }

  // ---- Bidding ----

  [Fact]
  public void Explain_bidding_while_the_others_bid()
  {
    var line = Next(Bidding(dealer: 0, current: 2, (1, Bid.Two)), Seen(CoachTip.Seats, CoachTip.Deal))!;

    line.Tip.Should().Be(CoachTip.Bidding);
    line.Text.Should().Be("Each player bids how many of the 6 tricks their team will take.");
    line.Note.Should().Be("The highest bid names trump.");
  }

  [Fact]
  public void Drop_the_bidding_step_when_it_is_the_learners_bid()
  {
    Coach.Fits(CoachTip.Bidding, View(AnasBidToBeatThree()), None).Should().BeFalse();
    Next(AnasBidToBeatThree(), Seen(CoachTip.Seats, CoachTip.Deal))!.Tip.Should().Be(CoachTip.YourBid);
  }

  [Fact]
  public void Suggest_the_advised_bid_with_its_reason_in_words()
  {
    var line = Next(Advised(AnasBidToBeatThree(), new Advice(AdviceReason.TooWeak) { Bid = Bid.Pass, Trump = Suit.Hearts, Tricks = 3 }),
      AllBut(CoachTip.YourBid))!;

    line.Title.Should().Be("YOUR BID");
    line.Text.Should().Be("Your team should take about 3 tricks: not enough to beat 3. Pass.");
    line.Focus!.Bid.Should().Be(Bid.Pass);
    line.OnMove.Should().BeTrue();
    line.Note.Should().Be("HOSS: you play alone and need all 6 tricks, +12 or −12.");
  }

  [Theory]
  [InlineData(AdviceReason.WhatYouCanMake, Bid.Five, "Your team should take about 5 tricks with {H} as trump: bid 5.")]
  [InlineData(AdviceReason.LeastThatWins, Bid.Three, "Your team should take about 5 tricks with {H} as trump: bid 3, the least that wins.")]
  [InlineData(AdviceReason.GoHoss, Bid.Hoss, "Your cards can take all 6 alone with {H} as trump: go Hoss.")]
  [InlineData(AdviceReason.GoDoubleHoss, Bid.DoubleHoss, "Your cards can take all 6 alone: go Double Hoss.")]
  public void Word_each_bids_reason(AdviceReason reason, Bid bid, string text)
  {
    var game = Advised(Bidding(dealer: 0, current: 0, (1, Bid.Two), (2, Bid.Pass), (3, Bid.Pass)),
      new Advice(reason) { Bid = bid, Trump = Suit.Hearts, Tricks = 5 });

    var line = Next(game, AllBut(CoachTip.YourBid))!;

    line.Text.Should().Be(text.Replace("{H}", S(Suit.Hearts)));
    line.Focus!.Bid.Should().Be(bid);
  }

  [Fact]
  public void Word_a_pass_with_too_few_tricks_to_bid_at_all()
  {
    var game = Advised(Bidding(dealer: 3, current: 0, (1, Bid.Pass)), new Advice(AdviceReason.TooWeak) { Bid = Bid.Pass, Trump = Suit.Clubs, Tricks = 1 });

    Next(game, AllBut(CoachTip.YourBid))!.Text.Should().Be("Your team should take about 1 trick: too few to bid. Pass.");
  }

  [Fact]
  public void Suggest_passing_when_the_partner_holds_the_high_bid()
  {
    var game = Advised(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Three), (3, Bid.Pass)),
      new Advice(AdviceReason.PartnerHasTheBid) { Bid = Bid.Pass, Trump = Suit.Hearts, Tricks = 2 });

    var line = Next(game, AllBut(CoachTip.YourBid))!;

    line.Text.Should().Be("Cy has the high bid: pass and let your team play it.");
    line.Focus!.Bid.Should().Be(Bid.Pass);
  }

  [Fact]
  public void Tell_a_stuck_dealer_to_bid_the_least()
  {
    var game = Advised(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)),
      new Advice(AdviceReason.MustBid) { Bid = Bid.One, Trump = Suit.Hearts, Tricks = 2 });

    var line = Next(game, AllBut(CoachTip.YourBid))!;

    line.Text.Should().Be("Everyone passed, so you must bid. Bid 1: the least allowed.");
    line.Focus!.Bid.Should().Be(Bid.One);
  }

  [Fact]
  public void Tell_a_stuck_dealer_to_bid_more_than_the_least_when_advised()
  {
    var game = Advised(Bidding(dealer: 0, current: 0, (1, Bid.Pass), (2, Bid.Pass), (3, Bid.Pass)),
      new Advice(AdviceReason.MustBid) { Bid = Bid.Four, Trump = Suit.Hearts, Tricks = 4 });

    Next(game, AllBut(CoachTip.YourBid))!.Text.Should().Be("Everyone passed, so you must bid. Bid 4.");
  }

  [Fact]
  public void Suggest_passing_against_a_hoss()
  {
    var game = Advised(Bidding(dealer: 0, current: 0, (1, Bid.Hoss)), new Advice(AdviceReason.TheyWentHoss) { Bid = Bid.Pass, Trump = Suit.Hearts, Tricks = 1 });

    var line = Next(game, AllBut(CoachTip.YourBid))!;

    line.Text.Should().Be("Ben went Hoss: pass, and try to take one trick.");
    line.Focus!.Bid.Should().Be(Bid.Pass);
  }

  [Fact]
  public void Explain_the_bid_and_point_at_nothing_without_advice()
  {
    var line = Next(AnasBidToBeatThree(), AllBut(CoachTip.YourBid))!;

    line.Text.Should().Be("Bid how many of the 6 tricks your team will take, or pass.");
    line.Focus.Should().BeNull();
    line.OnMove.Should().BeTrue();
  }


  // ---- Going Hoss ----

  [Fact]
  public void Explain_going_hoss_when_someone_goes_alone()
  {
    var line = Next(HossSwap(["JS", "JC", "AS", "KS", "QS", "9H"]), AllBut(CoachTip.Hoss))!;

    line.Tip.Should().Be(CoachTip.Hoss);
    line.Text.Should().Be("You went Hoss: you play alone and need all 6 tricks.");
    line.Note.Should().Be("+12 for all 6, −12 at the first trick lost.");
    line.Focus!.Seat.Should().Be(0);
  }

  // ---- Naming trump ----

  [Fact]
  public void Suggest_the_advised_suit_to_the_bid_winner()
  {
    var game = Advised(Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH", "JH", "9C"]) with { WinningBid = new BidView(Ana, 0, Bid.Three) },
      new Advice(AdviceReason.StrongestSuit) { Trump = Suit.Hearts });

    var line = Next(game, None)!;

    line.Tip.Should().Be(CoachTip.Trump);
    line.Title.Should().Be("NAME TRUMP");
    line.Text.Should().Be("You won the bid, so you name trump. Hearts is your strongest.");
    line.Note.Should().Be("Tap it, then CONFIRM.");
    line.OnMove.Should().BeTrue();
    line.Focus!.Suit.Should().Be(Suit.Hearts);
    line.Focus.Cards.Should().BeEquivalentTo(Cards("AH", "JH"), "the cards that make it strong");
  }

  [Fact]
  public void Suggest_the_suit_for_all_six_after_going_hoss()
  {
    var game = Advised(Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH", "JH", "9C"]) with { WinningBid = new BidView(Ana, 0, Bid.Hoss) },
      new Advice(AdviceReason.BestForHoss) { Trump = Suit.Hearts });

    Next(game, AllBut(CoachTip.Trump))!.Text.Should().Be("You went Hoss, so you name trump. Hearts gives you the best chance at all 6.");
  }

  [Fact]
  public void Ask_for_trump_and_point_at_no_suit_without_advice()
  {
    var line = Next(Dealt(GameStage.SelectingTrump, current: 0, hand: ["AH", "JH", "9C"]) with { WinningBid = new BidView(Ana, 0, Bid.Three) }, None)!;

    line.Text.Should().Be("You won the bid, so you name trump.");
    line.Focus.Should().BeNull();
  }

  [Fact]
  public void Say_who_names_trump_when_someone_else_won_the_bid()
  {
    var line = Next(Dealt(GameStage.SelectingTrump, current: 3, hand: ["AH", "JH"]) with { WinningBid = new BidView(4, 3, Bid.Three) }, None)!;

    line.Text.Should().Be("Dee won the bid, so Dee names trump.");
    line.Focus!.Seat.Should().Be(3);
    line.Button.Should().Be("GOT IT");
  }

  // ---- The trump ladder, in two steps ----

  [Fact]
  public void Show_the_trump_ladder_once_trump_is_named()
  {
    var line = Next(FirstTrick(["9D", "JD", "AH", "KS"], trump: Suit.Hearts), None)!;

    line.Tip.Should().Be(CoachTip.Ladder);
    line.Title.Should().Be($"TRUMP IS HEARTS {S(Suit.Hearts)}");
    line.Text.Should().Be("Trump beats every other suit. Its two jacks, the bars, are on top.");
    line.Ladder.Should().Be(CoachLadder.Trump);
    line.Button.Should().Be("NEXT");
    line.HoldsBots.Should().BeTrue("the ladder covers the felt: the bots wait while it shows");
    line.Focus!.Cards.Should().BeEquivalentTo(Cards("JD", "AH"), "the learner's own trumps glow, the left bar with them");
  }

  [Theory]
  [InlineData(Suit.Hearts, "Diamonds")]
  [InlineData(Suit.Clubs, "Spades")]
  public void Show_the_other_suits_after_the_trump_ladder(Suit trump, string sameColour)
  {
    var line = Next(FirstTrick(["9D"], trump: trump), Seen(CoachTip.Ladder))!;

    line.Tip.Should().Be(CoachTip.OtherSuits);
    line.Text.Should().Be($"Other suits run A down to 9. {sameColour} lost its jack: it's trump now.");
    line.Note.Should().Be("Only the suit led can win, if nobody plays trump.");
    line.Ladder.Should().Be(CoachLadder.OtherSuits);
    line.Button.Should().Be("GOT IT");
    line.HoldsBots.Should().BeTrue();
  }

  [Fact]
  public void Never_show_the_other_suits_before_the_trump_ladder()
  {
    Coach.Fits(CoachTip.OtherSuits, View(FirstTrick(["9D"])), None).Should().BeFalse();
  }

  [Fact]
  public void Drop_the_ladder_once_the_first_trick_is_taken()
  {
    Coach.Fits(CoachTip.Ladder, View(Playing(["9D"], current: 1, leader: 1, plays: [])), None).Should().BeFalse();
  }

  // ---- Leading ----

  [Theory]
  [InlineData(AdviceReason.DrawTrumps, "JD", "You lead. Your team bid: lead J{D} to draw their trumps.")]
  [InlineData(AdviceReason.LeadTrump, "JD", "You lead. Lead J{D}, a trump.")]
  [InlineData(AdviceReason.LeadBoss, "AS", "You lead. Try A{S}: nothing anyone else holds in its suit beats it.")]
  [InlineData(AdviceReason.LeadLow, "9D", "You lead. Nothing sure to win: lead 9{D}.")]
  [InlineData(AdviceReason.OnlyCard, "9D", "You lead 9{D}: your only card.")]
  public void Suggest_the_advised_lead_in_words(AdviceReason reason, string card, string text)
  {
    var game = Advised(FirstTrick(["9D", "JD", "AS", "KS"], current: 0, leader: 0), new Advice(reason) { Card = Card.Parse(card) });

    var line = Next(game, Seen(CoachTip.Ladder, CoachTip.OtherSuits))!;

    line.Tip.Should().Be(CoachTip.Lead);
    line.Title.Should().Be("YOUR LEAD");
    line.Text.Should().Be(text.Replace("{D}", S(Suit.Diamonds)).Replace("{S}", S(Suit.Spades)));
    line.Focus!.Cards.Should().BeEquivalentTo(One(card));
    line.OnMove.Should().BeTrue();
  }

  [Fact]
  public void Ask_for_a_lead_and_point_at_no_card_without_advice()
  {
    var line = Next(FirstTrick(["9D", "JD", "AS", "KS"], current: 0, leader: 0), Seen(CoachTip.Ladder, CoachTip.OtherSuits))!;

    line.Text.Should().Be("You lead: any card you hold.");
    line.Focus.Should().BeNull();
  }

  // ---- Following ----

  [Fact]
  public void Suggest_the_advised_card_when_the_trick_is_lost()
  {
    var line = Next(Advised(AnasTurnToFollowSpades(), new Advice(AdviceReason.CantWin) { Card = Card.Parse("10S") }), AllBut(CoachTip.Follow))!;

    line.Tip.Should().Be(CoachTip.Follow);
    line.Title.Should().Be("FOLLOW SUIT");
    line.Text.Should().Be($"{S(Suit.Spades)} was led, so play a {S(Suit.Spades)}. You can't take it: play 10{S(Suit.Spades)}.");
    line.Focus!.Cards.Should().BeEquivalentTo(One("10S"));
  }

  [Fact]
  public void Suggest_the_advised_card_when_the_partner_is_winning()
  {
    var game = Advised(Playing(["KS", "10S", "AH"], current: 0, leader: 1, plays: [(1, "9S"), (2, "AS"), (3, "QS")]),
      new Advice(AdviceReason.PartnerWinning) { Card = Card.Parse("10S") });

    Next(game, AllBut(CoachTip.Follow))!.Text.Should().Be($"{S(Suit.Spades)} was led, so play a {S(Suit.Spades)}. Cy is winning: play 10{S(Suit.Spades)}.");
  }

  [Fact]
  public void Say_why_to_take_the_trick_from_the_partner_when_an_opponent_plays_after()
  {
    // Cy led 10S, Dee followed 9S: Cy is winning, and Ben plays after Ana.
    var game = Advised(Playing(["KS", "QS", "AH"], current: 0, leader: 2, plays: [(2, "10S"), (3, "9S")], trump: Suit.Spades),
      new Advice(AdviceReason.OvertakePartner) { Card = Card.Parse("KS"), NextOpponent = new Seat(1) });

    var line = Next(game, AllBut(CoachTip.Follow))!;

    line.Text.Should().Be($"{S(Suit.Spades)} was led, so play a {S(Suit.Spades)}. Cy is winning, but Ben plays after you: take it with K{S(Suit.Spades)} to keep it.");
    line.Focus!.Cards.Should().BeEquivalentTo(One("KS"));
  }

  [Fact]
  public void Suggest_the_advised_card_that_takes_the_trick()
  {
    var game = Advised(Playing(["KS", "AS", "10S"], current: 0, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "JS")]),
      new Advice(AdviceReason.TakeIt) { Card = Card.Parse("KS") });

    var line = Next(game, AllBut(CoachTip.Follow))!;

    line.Text.Should().Be($"{S(Suit.Spades)} was led, so play a {S(Suit.Spades)}. K{S(Suit.Spades)} can take it.");
    line.Focus!.Cards.Should().BeEquivalentTo(One("KS"));
  }

  [Fact]
  public void Suggest_the_advised_trump_when_the_learner_cannot_follow()
  {
    var game = Advised(Playing(["JH", "AH", "9C"], current: 0, leader: 1, plays: [(1, "QS")]), new Advice(AdviceReason.TrumpIt) { Card = Card.Parse("AH") });

    var line = Next(game, AllBut(CoachTip.Follow))!;

    line.Text.Should().Be($"No {S(Suit.Spades)}? Play anything. Trump it with A{S(Suit.Hearts)}.");
    line.Focus!.Cards.Should().BeEquivalentTo(One("AH"));
  }

  [Fact]
  public void Say_when_the_advised_card_is_the_only_one()
  {
    var game = Advised(AnasTurnToFollowSpades(), new Advice(AdviceReason.OnlyCard) { Card = Card.Parse("10S") });

    Next(game, AllBut(CoachTip.Follow))!.Text.Should().Be($"{S(Suit.Spades)} was led, so play a {S(Suit.Spades)}. 10{S(Suit.Spades)} is your only card.");
  }

  [Fact]
  public void Say_what_to_follow_and_point_at_no_card_without_advice()
  {
    var line = Next(AnasTurnToFollowSpades(), AllBut(CoachTip.Follow))!;

    line.Text.Should().Be($"{S(Suit.Spades)} was led, so play a {S(Suit.Spades)}.");
    line.Focus.Should().BeNull();
  }

  [Fact]
  public void Wait_for_the_learners_turn_to_coach_following()
  {
    Next(AnasTurnToFollowSpades() with { CurrentSeat = 3 }, AllBut(CoachTip.Follow)).Should().BeNull();
  }

  // ---- The score ----

  [Fact]
  public void Score_the_hand_as_it_went_and_end_the_lesson()
  {
    var line = Next(Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5), None)!;

    line.Tip.Should().Be(CoachTip.Scoring);
    line.Title.Should().Be("SCORING");
    line.Text.Should().Be("Your team bid 4 and took 5: +5. Only the bidders score.");
    line.Note.Should().Be("Set: minus the bid. First team to 31 wins.");
    line.Last.Should().BeTrue();
    line.Button.Should().Be("PLAY ON");
  }

  [Fact]
  public void Score_a_set_for_the_other_team()
  {
    Next(Scored(bidder: 1, bid: Bid.Three, taken: 1, points: -3, played: 5), None)!.Text
      .Should().Be("Their team bid 3 and took 1: −3. Only the bidders score.");
  }

  [Fact]
  public void Explain_the_first_hands_score_once_the_next_hand_is_dealt()
  {
    // The next deal clears LastHand before the learner closes the summary: the score comes from the hand's history.
    var dealt = AnasBidToBeatThree() with
    {
      HandNumber = 2,
      LastHand = null,
      History = [new HandHistoryView(1, Dealer: 1, Bidder: 0, Team.NorthSouth, Bid.Four, BidderTricks: 5, NorthSouthPoints: 5, EastWestPoints: 0, new ScoresView(5, 0))],
    };

    var line = Next(dealt, Seen(CoachTip.Seats, CoachTip.Deal, CoachTip.Bidding))!;

    line.Tip.Should().Be(CoachTip.Scoring, "the lesson is one hand: nothing of the next hand comes first");
    line.Text.Should().Be("Your team bid 4 and took 5: +5. Only the bidders score.");
  }

  [Fact]
  public void Explain_the_score_before_anything_of_the_next_hand()
  {
    // A lesson is one hand: in the next hand's bidding (a bot went Hoss, say) the score is still the step left.
    var nextHand = AnasBidToBeatThree() with { LastHand = Scored(bidder: 0, bid: Bid.Four, taken: 5, points: 5).LastHand };

    Next(nextHand, Seen(CoachTip.Seats, CoachTip.Deal)).Should().Match<CoachLine>(l => l.Tip == CoachTip.Scoring);
  }

  // ---- One step at a time ----

  [Fact]
  public void Take_each_step_once()
  {
    Next(AnasBidToBeatThree(), Seen(CoachTip.Seats, CoachTip.Deal, CoachTip.Bidding, CoachTip.YourBid)).Should().BeNull();
  }

  [Fact]
  public void Coach_nobody_who_only_watches()
  {
    Coach.Next(TableView.For(Dealt(GameStage.ReadyToDeal, dealer: 0), playerId: null), None).Should().BeNull();
  }

  [Fact]
  public void Keep_every_step_short()
  {
    var lines = new[]
    {
      Next(Dealt(GameStage.ReadyToDeal, dealer: 0), None)!,
      Next(AnasBidToBeatThree(), AllBut(CoachTip.YourBid))!,
      Next(FirstTrick(["9D", "JD"]), None)!,
      Next(FirstTrick(["9D"]), Seen(CoachTip.Ladder))!,
      Next(AnasTurnToFollowSpades(), AllBut(CoachTip.Follow))!,
    };

    lines.Should().OnlyContain(l => l.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length <= 16, "about a dozen words a step");
  }
}
