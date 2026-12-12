using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests;

// Cid (NS) bid One with Spades trump; in SpadesHand NorthSouth takes 3 tricks and EastWest takes 3.
public class HossGameLastHandShould
{
  private static readonly V1.HandScored Scored = new(Team.NorthSouth, 3, new GameScore(3, 0));

  private static readonly object[] HandOver = [.. PlayingSpades, .. SpadesTricks(6), Scored];

  [Fact]
  public void Remember_the_last_completed_trick_during_the_hand()
  {
    var game = Given([.. PlayingSpades, .. SpadesTricks(2)]);

    game.LastTrick.Should().Be(game.TricksTaken[1]);
  }

  [Fact]
  public void Keep_the_last_trick_after_the_hand_is_scored()
  {
    var game = Given(HandOver);

    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.TricksTaken.Should().BeEmpty();
    game.LastTrick!.Winner.Should().Be(new Seat(1));
    game.LastTrick.Plays.Select(p => p.Card).Should().Equal(Cards("10D 9H 10H 9D"));
  }

  [Fact]
  public void Keep_the_hands_result_after_it_is_scored()
  {
    var game = Given(HandOver);

    game.LastHand.Should().Be(new HandResult(1, new PlacedBid(Cid, new Seat(2), Bid.One), Suit.Spades, LoneSeat: null,
      Points: 3, NorthSouthTricks: 3, EastWestTricks: 3));
    game.LastHand!.BiddingTeam.Should().Be(Team.NorthSouth);
  }

  [Fact]
  public void Record_the_lone_player_in_the_result_of_a_Hoss_hand()
  {
    var game = Given([.. AnnPlaysAloneSpades, new V1.HandScored(Team.NorthSouth, -12, new GameScore(-12, 0))]);

    game.LastHand!.LoneSeat.Should().Be(new Seat(0));
    game.LastHand.WinningBid.Bid.Should().Be(Bid.Hoss);
  }

  [Fact]
  public void Keep_the_last_trick_and_result_once_the_game_is_won()
  {
    var game = Given([.. HandOver, new V1.GameWon(Team.NorthSouth)]);

    game.LastTrick.Should().NotBeNull();
    game.LastHand.Should().NotBeNull();
  }

  [Fact]
  public void Clear_the_last_trick_and_result_at_the_next_deal()
  {
    var game = Given([.. HandOver, new V1.HandDealt(2, new Seat(2), FirstHands)]);

    game.LastTrick.Should().BeNull();
    game.LastHand.Should().BeNull();
  }
}
