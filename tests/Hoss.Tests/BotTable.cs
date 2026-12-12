using Hoss.Domain;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests;

/// <summary>Test builders for tables with bots.</summary>
public static class BotTable
{
  public static V1.BotSeated Bot(int id, string name, Team team, int seat, BotLevel level = BotLevel.Easy) =>
    new(new PlayerId(id), name, team, new Seat(seat), level);

  /// <summary>Ann (human, NS, seat 0) and three Easy bots; Ann is ready, so the bot in seat 1 deals.</summary>
  public static object[] AnnAndThreeBots { get; } =
  [
    Created,
    Joined(1, "Ann", Team.NorthSouth, 0),
    Bot(2, "Ada", Team.EastWest, 1), Bot(3, "Bix", Team.NorthSouth, 2), Bot(4, "Cleo", Team.EastWest, 3),
    Ready(1),
  ];

  /// <summary>Four bots seated straight from events (AddBot refuses the fourth: only the simulation plays this).</summary>
  public static object[] FourBots(BotLevel north, BotLevel east, BotLevel south, BotLevel west) =>
  [
    Created,
    Bot(1, "Ada", Team.NorthSouth, 0, north), Bot(2, "Bix", Team.EastWest, 1, east),
    Bot(3, "Cleo", Team.NorthSouth, 2, south), Bot(4, "Dot", Team.EastWest, 3, west),
  ];
}
