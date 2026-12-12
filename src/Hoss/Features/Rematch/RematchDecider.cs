using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.Rematch;

public static class RematchDecider
{
  /// <summary>
  /// The finished game's side: the first press records the new game; every later press adds nothing (the
  /// endpoint answers with the game already started).
  /// </summary>
  public static IReadOnlyList<object> Decide(Rematch command, HossGame state) =>
    state.Player(command.PlayerId) is null ? [new PlayerNotInGame(command.PlayerId)]
    : state.Stage != GameStage.Finished ? [new WrongStage(GameStage.Finished, state.Stage)]
    : state.RematchGameId is not null ? []
    : [new V1.RematchStarted(command.NewGameId)];

  /// <summary>
  /// The new game's stream: a lobby with the same four players in the same seats (and so teams), joined in
  /// id order so each keeps their id. Nobody is ready; the deal starts from the usual first dealer.
  /// </summary>
  public static IReadOnlyList<object> NewGame(HossGame finished, GameId newGameId) =>
  [
    new V1.GameCreated(newGameId),
    .. finished.Players.OrderBy(p => p.Id.Value).Select(p => new V1.PlayerJoined(p.Id, p.Name, p.Team, p.Seat)),
  ];
}
