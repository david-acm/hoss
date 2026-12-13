using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.PlayCard;

// Bob (seat 1) dealt, Cid (seat 2) won the bid, named Spades and leads (decision 11). Hands are Table.FirstHands; the scripted hand
// is Table.SpadesHand (NorthSouth takes 3 tricks, EastWest 3).
public class PlayCardDeciderShould
{
  private static IReadOnlyList<object> PlayCard(HossGame state, PlayerId player, string card) =>
    Hoss.Features.PlayCard.PlayCardDecider.Decide(new Hoss.Features.PlayCard.PlayCard(player, Card.Parse(card)), state);

  private static HossGame Playing(params object[] events) => Given([.. PlayingSpades, .. events]);

  /// <summary>The whole scripted hand but its last card (Ann's 9D), after <paramref name="before"/> and <paramref name="bidding"/>.</summary>
  private static HossGame LastCardToPlay(object[] bidding, params object[] before) =>
    Given([.. ReadyToDeal, .. before, Dealt, .. bidding, new V1.TrumpSelected(Cid, Suit.Spades),
      .. SpadesTricks(5), .. SpadesHand[5].Plays.Take(3)]);

  /// <summary>Cid bid <paramref name="bid"/> and named Spades; <paramref name="tricks"/> tricks of the scripted hand are in and three cards of the next.</summary>
  private static HossGame LastCardOfTrick(Bid bid, int tricks) =>
    Given([.. Bidding, .. BiddingWonBy(Cid, bid), new V1.TrumpSelected(Cid, Suit.Spades),
      .. SpadesTricks(tricks), .. SpadesHand[tricks].Plays.Take(3)]);

  [Fact]
  public void Let_the_bid_winner_lead_any_card() =>
    PlayCard(Playing(), Cid, "KH").Should().Equal(Played(Cid, "KH"));

  // Owner decision 11 (2026-12-13): the bid winner leads the first trick, not the player after the dealer.
  [Fact]
  public void Not_let_the_player_after_the_dealer_lead_when_someone_else_won_the_bid() =>
    PlayCard(Given([.. Bidding, .. BiddingWonBy(Bob, Bid.Two), new V1.TrumpSelected(Bob, Suit.Hearts)]), Cid, "KH")
      .Should().Equal(new NotYourTurn(Cid, new Seat(1)));

  [Fact]
  public void Let_a_bid_winner_who_is_not_after_the_dealer_lead() =>
    PlayCard(Given([.. Bidding, .. BiddingWonBy(Bob, Bid.Two), new V1.TrumpSelected(Bob, Suit.Hearts)]), Bob, "QH")
      .Should().Equal(Played(Bob, "QH"));

  [Fact]
  public void Reject_a_card_out_of_turn() =>
    PlayCard(Playing(), Dee, "AH").Should().Equal(new NotYourTurn(Dee, new Seat(2)));

  [Fact]
  public void Make_the_next_seat_clockwise_play_next() =>
    PlayCard(Playing(Played(Cid, "KH")), Ann, "JH").Should().Equal(new NotYourTurn(Ann, new Seat(3)));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    PlayCard(Playing(), new PlayerId(9), "KH").Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_a_card_before_trump_is_named() =>
    PlayCard(Given(SelectingTrump), Cid, "KH").Should().Equal(new WrongStage(GameStage.Playing, GameStage.SelectingTrump));

  [Fact]
  public void Reject_a_card_the_player_does_not_hold() =>
    PlayCard(Playing(), Cid, "AS").Should().Equal(new CardNotInHand(Cid, Card.Parse("AS")));

  [Fact]
  public void Reject_a_card_the_player_already_played() =>
    PlayCard(Playing(SpadesTricks(1)), Cid, "JS").Should().Equal(new CardNotInHand(Cid, Card.Parse("JS")));

  [Fact]
  public void Make_a_player_follow_the_led_suit_when_they_can() =>
    PlayCard(Playing(Played(Cid, "KH")), Dee, "QS").Should().Equal(new MustFollowSuit(Dee, Card.Parse("QS"), Suit.Hearts));

  [Fact]
  public void Let_a_player_who_cannot_follow_play_anything() =>
    PlayCard(Playing([.. SpadesTricks(2), Played(Dee, "AC")]), Ann, "KS").Should().Equal(Played(Ann, "KS"));

  [Fact]
  public void Let_the_left_bar_follow_a_trump_lead() =>
    PlayCard(Playing(Played(Cid, "JS"), Played(Dee, "QS")), Ann, "JC").Should().Equal(Played(Ann, "JC"));

  [Fact]
  public void Not_let_a_player_holding_trump_throw_off_on_a_trump_lead() =>
    PlayCard(Playing(Played(Cid, "JS"), Played(Dee, "QS")), Ann, "KD").Should().Equal(new MustFollowSuit(Ann, Card.Parse("KD"), Suit.Spades));

  [Fact]
  public void Give_a_complete_trick_to_its_highest_card() =>
    PlayCard(Playing(Played(Cid, "KH"), Played(Dee, "AH"), Played(Ann, "JH")), Bob, "QH")
      .Should().Equal(Played(Bob, "QH"), new V1.TrickWon(new Seat(3)));

  [Fact]
  public void Let_the_trick_winner_lead_the_next_trick() =>
    PlayCard(Playing(SpadesTricks(2)), Dee, "AC").Should().Equal(Played(Dee, "AC"));

  [Fact]
  public void Score_a_made_bid_as_the_tricks_taken_after_the_sixth_trick() =>
    PlayCard(LastCardToPlay(BiddingWonBy(Cid, Bid.One)), Ann, "9D").Should().Equal(
      Played(Ann, "9D"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, 3, new GameScore(3, 0)));

  [Fact]
  public void Score_a_set_bid_as_minus_the_bid() =>
    PlayCard(LastCardToPlay(BiddingWonBy(Cid, Bid.Four)), Ann, "9D").Should().Equal(
      Played(Ann, "9D"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, -4, new GameScore(-4, 0)));

  // Owner decision 12 (2026-12-13): a set hand ends at once. Cid bid 5, so EastWest's second trick (the fifth
  // trick of the hand) leaves NorthSouth unable to make it: −5, the last trick is never played.
  [Fact]
  public void End_a_set_bid_at_once_when_the_bidding_team_can_no_longer_make_it() =>
    PlayCard(LastCardOfTrick(Bid.Five, 4), Dee, "10C").Should().Equal(
      Played(Dee, "10C"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, -5, new GameScore(-5, 0)));

  [Fact]
  public void Move_the_deal_on_after_a_hand_set_early()
  {
    var state = LastCardOfTrick(Bid.Five, 4);
    var game = HossGame.Fold(state, PlayCard(state, Dee, "10C"));

    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.Dealer.Should().Be(new Seat(2));
    game.Scores.Should().Be(new GameScore(-5, 0));
    game.LastHand.Should().Be(new HandResult(1, new PlacedBid(Cid, new Seat(2), Bid.Five), Suit.Spades, null,
      Points: -5, NorthSouthTricks: 3, EastWestTricks: 2));
  }

  [Fact]
  public void Play_on_while_the_bidding_team_can_still_make_its_bid() =>
    PlayCard(LastCardOfTrick(Bid.Four, 4), Dee, "10C").Should().Equal(Played(Dee, "10C"), new V1.TrickWon(new Seat(1)));

  [Fact]
  public void Play_on_after_the_bidding_team_has_made_its_bid() =>
    PlayCard(LastCardOfTrick(Bid.Three, 3), Dee, "QD").Should().Equal(Played(Dee, "QD"), new V1.TrickWon(new Seat(0)));

  [Fact]
  public void Score_only_the_bidding_team_when_east_west_wins_the_bid() =>
    PlayCard(LastCardToPlay(BiddingWonBy(Dee, Bid.Two)), Ann, "9D").Should().Equal(
      Played(Ann, "9D"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.EastWest, 3, new GameScore(0, 3)));

  [Fact]
  public void Add_the_hand_to_the_running_totals() =>
    PlayCard(LastCardToPlay(BiddingWonBy(Cid, Bid.One), new V1.HandScored(Team.EastWest, 5, new GameScore(-2, 5))), Ann, "9D")
      .Should().Equal(Played(Ann, "9D"), new V1.TrickWon(new Seat(1)), new V1.HandScored(Team.NorthSouth, 3, new GameScore(1, 5)));

  [Fact]
  public void Win_the_game_when_the_bidding_team_reaches_31() =>
    PlayCard(LastCardToPlay(BiddingWonBy(Cid, Bid.One), new V1.HandScored(Team.NorthSouth, 6, new GameScore(28, 20))), Ann, "9D")
      .Should().Equal(
        Played(Ann, "9D"), new V1.TrickWon(new Seat(1)),
        new V1.HandScored(Team.NorthSouth, 3, new GameScore(31, 20)), new V1.GameWon(Team.NorthSouth));

  [Fact]
  public void Not_win_the_game_below_31() =>
    PlayCard(LastCardToPlay(BiddingWonBy(Cid, Bid.One), new V1.HandScored(Team.NorthSouth, 6, new GameScore(27, 30))), Ann, "9D")
      .Should().NotContain(e => e is V1.GameWon);

  [Fact]
  public void Reject_a_card_once_the_game_is_won() =>
    PlayCard(Given([.. PlayingSpades, new V1.GameWon(Team.NorthSouth)]), Cid, "KH")
      .Should().Equal(new WrongStage(GameStage.Playing, GameStage.Finished));
}
