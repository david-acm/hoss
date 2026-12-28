using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ChangeBotLevel;

public static class ChangeBotLevelDecider
{
  /// <summary>
  /// Any person seated in the lobby, as for AddBot, changes the level of any bot there until the game starts. The bot
  /// keeps its seat, name and id, and stays ready; nobody else's ready changes. The last change wins.
  /// </summary>
  public static IReadOnlyList<object> Decide(ChangeBotLevel command, HossGame state)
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

    if (state.Stage != GameStage.Lobby)
      return [new WrongStage(GameStage.Lobby, state.Stage)];

    if (state.Players.FirstOrDefault(p => p.Seat.Number == command.Seat) is not { Bot: not null } bot)
      return [new SeatNotABot(command.Seat)];

    return [new V1.BotTookSeat(bot.Seat, bot.Name, command.Level, command.By)];
  }
}
