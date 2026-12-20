using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Features.GetGame;

public class GameViewBotsShould
{
  [Fact]
  public void Show_each_bot_ready_with_its_level_and_humans_without_one()
  {
    var game = Given(
      Created,
      Joined(1, "Ann", Team.NorthSouth, 0),
      new V1.BotSeated(new PlayerId(2), "Ada", Team.EastWest, new Seat(1), BotLevel.Medium));

    GameView.For(game, viewer: null).Players.Select(p => (p.Name, p.Ready, p.Bot))
      .Should().Equal(("Ann", false, null), ("Ada", true, BotLevel.Medium));
  }
}
