using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.LeaveGame;

public static class LeaveGameDecider
{
  /// <summary>
  /// A person at the table leaves a game in play (docs/decisions/0004-leaving-a-game.md). The seat keeps its
  /// cards and waits for a stand-in bot or its player. The lobby has no leaving (a seat there stays taken, as
  /// before), and a won game has nothing left to leave.
  /// </summary>
  public static IReadOnlyList<object> Decide(LeaveGame command, HossGame state) =>
    state.Player(command.PlayerId) switch
    {
      null => [new PlayerNotInGame(command.PlayerId)],
      { Left: true } => [new PlayerLeftTheGame(command.PlayerId)],
      { Bot: not null } => [new NotAPerson(command.PlayerId)],
      _ when !Seating.InPlay(state) => [new GameNotInPlay(state.Stage)],
      var player => [new V1.PlayerLeft(player.Id, player.Seat)],
    };
}
