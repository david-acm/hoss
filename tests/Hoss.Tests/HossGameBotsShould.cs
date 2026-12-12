using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests;

public class HossGameBotsShould
{
  private static V1.BotSeated Bot(int id, string name, Team team, int seat, BotLevel level = BotLevel.Easy) =>
    new(new PlayerId(id), name, team, new Seat(seat), level);

  [Fact]
  public void Seat_a_bot_ready_with_its_level() =>
    Given(Created, Bot(1, "Ada", Team.EastWest, 1, BotLevel.Medium)).Players.Should().Equal(
      new SeatedPlayer(new PlayerId(1), "Ada", new Seat(1), Ready: true) { Bot = BotLevel.Medium });

  [Fact]
  public void Keep_humans_without_a_bot_level() =>
    Given(Created, Joined(1, "Ann", Team.NorthSouth, 0)).Players.Single().Bot.Should().BeNull();

  [Fact]
  public void Start_the_game_when_a_bot_takes_the_last_seat_next_to_three_ready_players()
  {
    var game = Given(
      Created,
      Joined(1, "Ann", Team.NorthSouth, 0), Ready(1),
      Joined(2, "Bob", Team.EastWest, 1), Ready(2),
      Joined(3, "Cid", Team.NorthSouth, 2), Ready(3),
      Bot(4, "Ada", Team.EastWest, 3));

    game.Stage.Should().Be(GameStage.ReadyToDeal);
    game.Dealer.Should().Be(HossGame.FirstDealer);
    game.CurrentSeat.Should().Be(HossGame.FirstDealer);
  }

  [Fact]
  public void Start_the_game_when_the_last_human_readies_next_to_bots()
  {
    var game = Given(
      Created,
      Joined(1, "Ann", Team.NorthSouth, 0),
      Bot(2, "Ada", Team.EastWest, 1), Bot(3, "Bix", Team.NorthSouth, 2), Bot(4, "Cleo", Team.EastWest, 3),
      Ready(1));

    game.Stage.Should().Be(GameStage.ReadyToDeal);
  }
}
