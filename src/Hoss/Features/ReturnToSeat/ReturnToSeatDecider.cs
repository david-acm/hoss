using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.ReturnToSeat;

public static class ReturnToSeatDecider
{
  /// <summary>
  /// A player who left comes back to their seat while the game is in play, whether it waited for them or a bot
  /// took it (the bot steps out; the player gets the seat's cards as they are now).
  /// </summary>
  public static IReadOnlyList<object> Decide(ReturnToSeat command, HossGame state) =>
    state.Player(command.PlayerId) switch
    {
      null => [new PlayerNotInGame(command.PlayerId)],
      { Left: false } => [new PlayerNotLeft(command.PlayerId)],
      _ when !Seating.InPlay(state) => [new GameNotInPlay(state.Stage)],
      var player => [new V1.PlayerReturned(player.Id, player.Seat)],
    };
}
