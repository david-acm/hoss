using Hoss.Domain;

namespace Hoss.Tests.Domain;

public class HandScoreShould
{
  [Theory]
  [InlineData(3, 3, 3)]
  [InlineData(3, 4, 4)]    // decision 3: the tricks taken, not the bid
  [InlineData(1, 6, 6)]
  [InlineData(6, 6, 6)]
  public void Score_the_tricks_taken_for_a_made_bid(int bid, int tricks, int points) =>
    HandScore.For(Team.NorthSouth, bid, tricks).Points.Should().Be(points);

  [Theory]
  [InlineData(3, 2, -3)]
  [InlineData(6, 5, -6)]
  [InlineData(1, 0, -1)]
  public void Score_minus_the_bid_when_set(int bid, int tricks, int points) =>
    HandScore.For(Team.NorthSouth, bid, tricks).Points.Should().Be(points);

  [Fact]
  public void Score_twelve_for_a_hoss_that_takes_all_six_tricks() =>
    HandScore.For(Team.EastWest, HandScore.HossBid, 6).Points.Should().Be(12);

  [Theory]
  [InlineData(5)]
  [InlineData(0)]
  public void Score_minus_twelve_for_a_hoss_that_drops_a_trick(int tricks) =>
    HandScore.For(Team.EastWest, HandScore.HossBid, tricks).Points.Should().Be(-12);

  [Fact]
  public void Score_twenty_four_for_a_double_hoss_that_takes_all_six_tricks() =>
    HandScore.For(Team.NorthSouth, HandScore.DoubleHossBid, 6).Points.Should().Be(24);

  [Fact]
  public void Score_minus_twenty_four_for_a_double_hoss_that_drops_a_trick() =>
    HandScore.For(Team.NorthSouth, HandScore.DoubleHossBid, 5).Points.Should().Be(-24);

  [Fact]
  public void Credit_an_east_west_bid_to_east_west()
  {
    // Legacy bug: an EastWest bid crashed scoring, and its points went to NorthSouth.
    var hand = HandScore.For(Team.EastWest, 2, 4);

    hand.BiddingTeam.Should().Be(Team.EastWest);
    hand.PointsFor(Team.EastWest).Should().Be(4);
    hand.PointsFor(Team.NorthSouth).Should().Be(0);
  }

  [Fact]
  public void Give_the_defenders_nothing_even_when_they_set_the_bid()
  {
    var hand = HandScore.For(Team.NorthSouth, 5, 1);

    hand.PointsFor(Team.NorthSouth).Should().Be(-5);
    hand.PointsFor(Team.EastWest).Should().Be(0);
  }

  [Theory]
  [InlineData(0)]
  [InlineData(7)]
  [InlineData(11)]
  [InlineData(13)]
  [InlineData(-1)]
  public void Reject_a_bid_that_does_not_exist(int bid) =>
    FluentActions.Invoking(() => HandScore.For(Team.NorthSouth, bid, 3))
      .Should().Throw<ArgumentOutOfRangeException>();

  [Theory]
  [InlineData(-1)]
  [InlineData(7)]
  public void Reject_an_impossible_trick_count(int tricks) =>
    FluentActions.Invoking(() => HandScore.For(Team.NorthSouth, 3, tricks))
      .Should().Throw<ArgumentOutOfRangeException>();
}
