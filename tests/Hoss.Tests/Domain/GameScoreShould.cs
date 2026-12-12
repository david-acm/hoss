using Hoss.Domain;

namespace Hoss.Tests.Domain;

public class GameScoreShould
{
  [Fact]
  public void Start_at_zero_with_no_winner()
  {
    GameScore.Zero.For(Team.NorthSouth).Should().Be(0);
    GameScore.Zero.For(Team.EastWest).Should().Be(0);
    GameScore.Zero.Winner.Should().BeNull();
    GameScore.Zero.IsOver.Should().BeFalse();
  }

  [Fact]
  public void Add_a_hand_to_the_bidding_team_only()
  {
    var score = GameScore.Zero
      .Add(HandScore.For(Team.EastWest, 2, 4))
      .Add(HandScore.For(Team.NorthSouth, 3, 3));

    score.Should().Be(new GameScore(NorthSouth: 3, EastWest: 4));
  }

  [Fact]
  public void Let_a_total_go_negative()
  {
    var score = GameScore.Zero.Add(HandScore.For(Team.EastWest, HandScore.HossBid, 5));

    score.EastWest.Should().Be(-12);
    score.IsOver.Should().BeFalse();
  }

  [Fact]
  public void Not_end_the_game_below_thirty_one()
  {
    var score = new GameScore(NorthSouth: 30, EastWest: -20);

    score.Winner.Should().BeNull();
    score.IsOver.Should().BeFalse();
  }

  [Theory]
  [InlineData(31)]
  [InlineData(36)]
  public void End_the_game_when_a_team_reaches_thirty_one_or_more(int total)
  {
    new GameScore(NorthSouth: 4, EastWest: total).Winner.Should().Be(Team.EastWest);
    new GameScore(NorthSouth: total, EastWest: 4).Winner.Should().Be(Team.NorthSouth);
    new GameScore(NorthSouth: total, EastWest: 4).IsOver.Should().BeTrue();
  }

  [Fact]
  public void End_the_game_after_a_hoss_and_four_six_bids_taking_every_trick()
  {
    // Legacy PlayCardShould.EndGameWhenGameReachesMaximumScore: +12, then +6 a hand until 36.
    var score = GameScore.Zero.Add(HandScore.For(Team.NorthSouth, HandScore.HossBid, 6));
    for (var hand = 0; hand < 3; hand++)
      score = score.Add(HandScore.For(Team.NorthSouth, 6, 6));

    score.NorthSouth.Should().Be(30);
    score.IsOver.Should().BeFalse();

    score = score.Add(HandScore.For(Team.NorthSouth, 6, 6));

    score.NorthSouth.Should().Be(36);
    score.Winner.Should().Be(Team.NorthSouth);
  }
}
