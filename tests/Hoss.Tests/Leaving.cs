using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests;

/// <summary>Test builders for players leaving a game, stand-in bots and players coming back.</summary>
public static class Leaving
{
  public static V1.PlayerLeft Left(PlayerId player, int seat) => new(player, new Seat(seat));

  public static V1.BotTookSeat StandIn(int seat, string name, PlayerId by, BotLevel level = BotLevel.Easy) =>
    new(new Seat(seat), name, level, by);

  public static V1.PlayerReturned Returned(PlayerId player, int seat) => new(player, new Seat(seat));

  /// <summary>Ann's Hoss with Spades trump, skipped exchange, the hand scored and North-South at 31: the game is won.</summary>
  public static object[] Won(params object[] before) =>
    [.. Table.AnnPlaysAloneSpades, .. before, new V1.HandScored(Team.NorthSouth, 12, new GameScore(31, 4)), new V1.GameWon(Team.NorthSouth)];
}
