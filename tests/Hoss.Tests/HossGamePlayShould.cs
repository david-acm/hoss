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

  [Theory]
  [InlineData(Bid.Hoss)]
  [InlineData(Bid.DoubleHoss)]
  public void Sit_the_partner_of_a_lone_player_out(Bid bid) =>
    (Given(SelectingTrump) with { WinningBid = new PlacedBid(Cid, new Seat(2), bid) })
      .ActiveSeats.Should().Be(ActiveSeats.ForLonePlayer(new Seat(2)));

  [Fact]
  public void Have_no_trick_before_trump_is_named() =>
    Given(SelectingTrump).CurrentTrick.Should().BeNull();
}
