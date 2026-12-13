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
    state.Player(command.PlayerId) is not { } player ? [new PlayerNotInGame(command.PlayerId)]
    : player.Left ? [new PlayerLeftTheGame(command.PlayerId)]
    : state.Stage != GameStage.Finished ? [new WrongStage(GameStage.Finished, state.Stage)]
    : state.RematchGameId is not null ? []
    : [new V1.RematchStarted(command.NewGameId)];

  /// <summary>
  /// The new game's stream: a lobby with the same four players in the same seats (and so teams), joined in
  /// id order so each keeps their id. A bot sits down again as the same bot (ready, as bots are); no human
  /// is ready. The deal starts from the usual first dealer. A stand-in bot for a player who left sits down as
  /// that bot (under its own name); a seat that waited for its player seats that player again. A person keeps their
  /// seat token: the new seat holds the same hash, so the token they already have opens it (nobody else's
  /// browser could be handed a fresh one).
  /// </summary>
  public static IReadOnlyList<object> NewGame(HossGame finished, GameId newGameId) =>
  [
    new V1.GameCreated(newGameId),
    .. finished.Players.OrderBy(p => p.Id.Value).Select(object (p) => p.Bot is { } level
      ? new V1.BotSeated(p.Id, p.DisplayName, p.Team, p.Seat, level)
      : new V2.PlayerJoinedV2(p.Id, p.Name, p.Team, p.Seat, p.SeatTokenHash)),
  ];
}
