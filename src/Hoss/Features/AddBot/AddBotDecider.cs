using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.AddBot;

public static class AddBotDecider
{
  /// <summary>
  /// A person seated at the table adds the bot (a bot's id, or a player who left, cannot), so no table of four bots
  /// ever forms. The same seating as JoinGame (the lowest free seat of the chosen team, the next id in join order),
  /// with a bot name nobody at the table has.
  /// </summary>
  public static IReadOnlyList<object> Decide(AddBot command, HossGame state)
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

    var seat = state.FreeSeats(command.Team).Cast<Seat?>().FirstOrDefault();
    if (seat is null)
      return [new TeamFull(command.Team)];

    return [new V1.BotSeated(new PlayerId(state.Players.Count + 1), BotNames.NextFor(state), command.Team, seat.Value, command.Level)];
  }
}
