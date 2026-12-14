using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.AddBot;

public static class AddBotDecider
{
  /// <summary>
  /// The same seating as JoinGame (the lowest free seat of the chosen team, the next id in join order), with a bot
  /// name nobody at the table has. A bot may not take the last free seat unless a human is seated, so no table of
  /// four bots ever plays on its own; it is judged first, since a seated caller would always be that human. Then only
  /// a person seated at the table adds a bot (a bot's id, or a player who left, cannot).
  /// </summary>
  public static IReadOnlyList<object> Decide(AddBot command, HossGame state)
  {
    var lastSeat = state.Players.Count == Seat.Count - 1;
    if (lastSeat && state.Players.All(p => p.Bot is not null))
      return [new BotsNeedAHuman()];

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
