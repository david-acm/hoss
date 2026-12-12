using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.PlayCard;

// Bob (seat 1) dealt, Cid (seat 2) named Spades and leads. Hands are Table.FirstHands; the scripted hand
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

  [Fact]
  public void Let_the_player_after_the_dealer_lead_any_card() =>
    PlayCard(Playing(), Cid, "KH").Should().Equal(Played(Cid, "KH"));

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
