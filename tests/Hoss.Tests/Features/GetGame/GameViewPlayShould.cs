using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

public class GameViewPlayShould
{
  private static readonly HossGame TwoTricksAndACard = Given([.. PlayingSpades, .. SpadesTricks(2), Played(Dee, "AC")]);

  [Fact]
  public void Show_the_trump_the_trick_in_progress_and_the_last_trick()
  {
    var view = GameView.For(TwoTricksAndACard, viewer: null);

    view.Trump.Should().Be(Suit.Spades);
    view.CurrentTrick.Should().BeEquivalentTo(new TrickView(3, [new PlayView(3, Card.Parse("AC"))], WonBy: null));
    view.LastTrick.Should().BeEquivalentTo(new TrickView(2,
      [new PlayView(2, Card.Parse("KH")), new PlayView(3, Card.Parse("AH")), new PlayView(0, Card.Parse("JH")), new PlayView(1, Card.Parse("QH"))],
      WonBy: 3));
  }

  [Fact]
  public void Count_the_tricks_taken_per_team_and_per_seat()
  {
    var view = GameView.For(TwoTricksAndACard, viewer: null);

    view.TricksTaken.Should().Be(new TricksView(NorthSouth: 1, EastWest: 1));
    view.Players.Select(p => (p.Seat, p.Tricks)).Should().Equal((0, 0), (1, 0), (2, 1), (3, 1));
  }

  [Fact]
  public void Count_down_each_seats_cards_as_they_are_played_and_keep_hands_redacted()
  {
    var view = GameView.For(TwoTricksAndACard, viewer: Ann);

    view.Players.Select(p => (p.Seat, p.Cards)).Should().Equal((0, 4), (1, 4), (2, 4), (3, 3));
    view.Hand.Should().Equal(Cards("JC 9D KD KS"));
  }

  [Fact]
  public void Show_no_trick_before_play()
  {
    var view = GameView.For(Given(SelectingTrump), viewer: null);

    view.Trump.Should().BeNull();
    view.CurrentTrick.Should().BeNull();
    view.LastTrick.Should().BeNull();
    view.TricksTaken.Should().Be(new TricksView(0, 0));
  }

  [Fact]
  public void Show_the_winner_and_scores_once_the_game_is_over()
  {
    var view = GameView.For(Given([.. PlayingSpades, .. SpadesTricks(6),
      new V1.HandScored(Team.NorthSouth, 3, new GameScore(31, 4)), new V1.GameWon(Team.NorthSouth)]), viewer: null);

    view.Stage.Should().Be(GameStage.Finished);
    view.Winner.Should().Be(Team.NorthSouth);
    view.Scores.Should().Be(new ScoresView(31, 4));
  }
}
