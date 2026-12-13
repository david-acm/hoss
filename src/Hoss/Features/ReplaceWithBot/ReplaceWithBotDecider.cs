using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ReplaceWithBot;

public static class ReplaceWithBotDecider
{
  /// <summary>
  /// Any person still at the table gives the seat of a player who left to a bot (the first tap wins: a seat a bot
  /// already took is refused). The bot plays the seat's cards under the seat's id; its name is one nobody at the
  /// table shows.
  /// </summary>
  public static IReadOnlyList<object> Decide(ReplaceWithBot command, HossGame state)
  {
    switch (state.Player(command.By))
    {
      case null:
        return [new PlayerNotInGame(command.By)];
      case { Left: true }:
        return [new PlayerLeftTheGame(command.By)];
      case { Bot: not null }:
        return [new NotAPerson(command.By)];
    }

    if (!Enum.IsDefined(command.Level))
      return [new UnknownBotLevel(command.Level)];

    if (!Seating.InPlay(state))
      return [new GameNotInPlay(state.Stage)];

    if (command.Seat is < 0 or >= Seat.Count || state.Players.FirstOrDefault(p => p.Seat.Number == command.Seat) is not { Waiting: true } left)
      return [new SeatNotLeft(command.Seat)];

    return [new V1.BotTookSeat(left.Seat, BotNames.StandInFor(state, left.Seat), command.Level, command.By)];
  }
}
