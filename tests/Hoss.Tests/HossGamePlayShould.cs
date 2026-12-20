using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

public class HossGamePlayShould
{
  [Fact]
  public void Start_play_with_the_named_trump_and_the_bid_winner_leading()
  {
    var game = Given(PlayingSpades);

    game.Stage.Should().Be(GameStage.Playing);
    game.Trump.Should().Be(Suit.Spades);
    game.TrickLeader.Should().Be(new Seat(2));
    game.CurrentSeat.Should().Be(new Seat(2));
    game.TrickPlays.Should().BeEmpty();
    game.TricksTaken.Should().BeEmpty();
  }

  // Owner decision 11 (2026-12-13): the bid winner leads the first trick.
  [Fact]
  public void Lead_from_the_bid_winner_even_when_another_player_sits_after_the_dealer()
  {
    var game = Given([.. Bidding, .. BiddingWonBy(Bob, Bid.Two), new V1.TrumpSelected(Bob, Suit.Hearts)]);

    game.TrickLeader.Should().Be(new Seat(1));
    game.CurrentSeat.Should().Be(new Seat(1));
  }

  // Streams stored before decision 11 changed (2026-12-13) had the player after the dealer lead whoever won the bid.
  [Fact]
  public void Replay_a_hand_stored_with_the_player_after_the_dealer_leading()
  {
    var game = Given([.. Bidding, .. BiddingWonBy(Bob, Bid.Two), new V1.TrumpSelected(Bob, Suit.Spades), .. SpadesTricks(6),
      new V1.HandScored(Team.EastWest, 3, new GameScore(0, 3))]);

    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.Scores.Should().Be(new GameScore(0, 3));
    game.LastHand.Should().Be(new HandResult(1, new PlacedBid(Bob, new Seat(1), Bid.Two), Suit.Spades, null,
      Points: 3, NorthSouthTricks: 3, EastWestTricks: 3));
  }

  [Fact]
  public void Replay_a_first_trick_stored_with_the_player_after_the_dealer_leading()
  {
    var game = Given([.. Bidding, .. BiddingWonBy(Bob, Bid.Two), new V1.TrumpSelected(Bob, Suit.Spades), .. SpadesTricks(1)]);

    game.TricksTaken.Single().Leader.Should().Be(new Seat(2));
    game.CurrentSeat.Should().Be(new Seat(2));
  }

  [Fact]
  public void Play_with_all_four_seats_after_a_normal_bid()
  {
    var game = Given(PlayingSpades);

    game.ActiveSeats.Should().Be(ActiveSeats.Everyone);
    game.CurrentTrick!.Active.Count.Should().Be(4);
  }

  [Fact]
  public void Play_three_card_tricks_with_the_lone_player_leading()
  {
    // Ann (seat 0) hosses, so her partner Cid (seat 2) sits out and Ann, the bid winner, leads (decision 11).
    var game = Given(AnnPlaysAloneSpades);

    game.CurrentSeat.Should().Be(new Seat(0));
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
