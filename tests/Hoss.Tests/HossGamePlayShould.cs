using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

public class HossGamePlayShould
{
  [Fact]
  public void Start_play_with_the_named_trump_and_the_player_after_the_dealer_leading()
  {
    var game = Given(PlayingSpades);

    game.Stage.Should().Be(GameStage.Playing);
    game.Trump.Should().Be(Suit.Spades);
    game.TrickLeader.Should().Be(new Seat(2));
    game.CurrentSeat.Should().Be(new Seat(2));
    game.TrickPlays.Should().BeEmpty();
    game.TricksTaken.Should().BeEmpty();
  }

  [Fact]
  public void Lead_from_the_player_after_the_dealer_whoever_won_the_bid() =>
    Given([.. Bidding, .. BiddingWonBy(Bob, Bid.Two), new V1.TrumpSelected(Bob, Suit.Hearts)])
      .CurrentSeat.Should().Be(new Seat(2));

  [Fact]
  public void Play_with_all_four_seats_after_a_normal_bid()
  {
    var game = Given(PlayingSpades);

    game.ActiveSeats.Should().Be(ActiveSeats.Everyone);
    game.CurrentTrick!.Active.Count.Should().Be(4);
  }

  [Fact]
  public void Play_three_card_tricks_and_skip_a_partner_who_sits_out_for_the_first_lead()
  {
    // Ann (seat 0) hosses, so Cid (seat 2, after the dealer) sits out and Dee leads (rule 11).
    var game = Given([.. Bidding, Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Hoss),
      new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)), new V1.TrumpSelected(Ann, Suit.Spades)]);

    game.CurrentSeat.Should().Be(new Seat(3));
    game.CurrentTrick!.Active.Should().Be(ActiveSeats.ForLonePlayer(new Seat(0)));
    game.CurrentTrick.Active.Count.Should().Be(3);
  }

  [Fact]
  public void Have_no_trick_before_trump_is_named() =>
    Given(SelectingTrump).CurrentTrick.Should().BeNull();

  [Fact]
  public void Take_a_played_card_out_of_the_hand_and_put_it_on_the_trick()
  {
    var game = Given([.. PlayingSpades, Played(Cid, "KH")]);

    game.Hands[new Seat(2)].Should().Equal(Cards("9C KC JD 9H JS"));
    game.TrickPlays.Should().Equal(new Play(new Seat(2), Card.Parse("KH")));
    game.CurrentSeat.Should().Be(new Seat(3));
    game.CurrentTrick!.Led.Should().Be(Card.Parse("KH"));
  }

  [Fact]
  public void Give_the_trick_to_its_winner_who_leads_next()
  {
    var game = Given([.. PlayingSpades, .. SpadesTricks(2)]);

    game.TrickPlays.Should().BeEmpty();
    game.TrickLeader.Should().Be(new Seat(3));
    game.CurrentSeat.Should().Be(new Seat(3));
    game.TricksTaken.Select(t => t.Winner).Should().Equal(new Seat(2), new Seat(3));
    game.TricksTaken[1].Plays.Select(p => p.Card.ToString()).Should().Equal("KH", "AH", "JH", "QH");
    game.TricksWonBy(Team.NorthSouth).Should().Be(1);
    game.TricksWonBy(Team.EastWest).Should().Be(1);
    game.TricksWonBy(new Seat(3)).Should().Be(1);
    game.TricksWonBy(new Seat(0)).Should().Be(0);
  }

  [Fact]
  public void Score_the_hand_and_pass_the_deal_clockwise()
  {
    var game = Given([.. PlayingSpades, .. SpadesTricks(6), new V1.HandScored(Team.NorthSouth, 3, new GameScore(3, 0))]);

    game.Scores.Should().Be(new GameScore(3, 0));
    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.Dealer.Should().Be(new Seat(2));
    game.CurrentSeat.Should().Be(new Seat(2));
    game.Trump.Should().BeNull();
    game.TrickLeader.Should().BeNull();
    game.TrickPlays.Should().BeEmpty();
    game.TricksTaken.Should().BeEmpty();
    game.Hands.Should().BeEmpty();
    game.WinningBid.Should().BeNull();
  }

  [Fact]
  public void Finish_the_game_with_the_winner()
  {
    var game = Given([.. PlayingSpades, .. SpadesTricks(6),
      new V1.HandScored(Team.NorthSouth, 3, new GameScore(31, 0)), new V1.GameWon(Team.NorthSouth)]);

    game.Stage.Should().Be(GameStage.Finished);
    game.Winner.Should().Be(Team.NorthSouth);
    game.CurrentSeat.Should().BeNull();
    game.Scores.Should().Be(new GameScore(31, 0));
  }
}
