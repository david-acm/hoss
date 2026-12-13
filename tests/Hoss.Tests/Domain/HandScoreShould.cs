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

  // Owner decision 12: a lone player's first lost trick ends the hand at once.
  [Theory]
  [InlineData(HandScore.HossBid, 1, 0)]
  [InlineData(HandScore.HossBid, 5, 4)]
  [InlineData(HandScore.DoubleHossBid, 2, 1)]
  public void End_a_hand_played_alone_at_the_first_trick_the_defenders_take(int bid, int played, int taken) =>
    HandScore.IsOver(bid, played, taken).Should().BeTrue();

  [Theory]
  [InlineData(HandScore.HossBid, 1)]
  [InlineData(HandScore.HossBid, 5)]
  [InlineData(HandScore.DoubleHossBid, 3)]
  public void Play_on_while_the_lone_player_takes_every_trick(int bid, int played) =>
    HandScore.IsOver(bid, played, played).Should().BeFalse();

  [Theory]
  [InlineData(HandScore.HossBid)]
  [InlineData(HandScore.DoubleHossBid)]
  public void End_a_hand_played_alone_after_six_tricks_all_taken(int bid) =>
    HandScore.IsOver(bid, 6, 6).Should().BeTrue();

  [Theory]
  [InlineData(3, 1, 0)]
  [InlineData(3, 3, 0)]    // the defenders have 3: the bidders can still take the last 3
  [InlineData(6, 4, 4)]
  [InlineData(1, 5, 0)]
  public void Play_on_while_the_bidding_team_can_still_make_its_bid(int bid, int played, int taken) =>
    HandScore.IsOver(bid, played, taken).Should().BeFalse();

  // Owner decision 12 (2026-12-13): "If a team has been set the round should end there is no point in keeping playing."
  [Theory]
  [InlineData(6, 1, 0)]    // bid 6: the first trick lost sets it
  [InlineData(4, 3, 0)]    // the defenders have 3 of 6: 4 is out of reach
  [InlineData(3, 5, 1)]    // the defenders have 4
  [InlineData(1, 6, 0)]
  public void End_an_ordinary_hand_once_the_bidding_team_can_no_longer_make_its_bid(int bid, int played, int taken) =>
    HandScore.IsOver(bid, played, taken).Should().BeTrue();

  [Theory]
  [InlineData(3, 3, 3)]
  [InlineData(3, 5, 3)]    // made: extra tricks count (decision 3), so play goes on
  [InlineData(1, 1, 1)]
  public void Play_all_six_tricks_once_the_bidding_team_has_made_its_bid(int bid, int played, int taken) =>
    HandScore.IsOver(bid, played, taken).Should().BeFalse();

  [Fact]
  public void End_an_ordinary_hand_after_the_sixth_trick() =>
    HandScore.IsOver(3, 6, 2).Should().BeTrue();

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
