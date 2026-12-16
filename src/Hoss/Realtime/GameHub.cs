using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.Lessons;
using Hoss.Features.QuickReactions;
using Microsoft.AspNetCore.SignalR;
using Polecat;

namespace Hoss.Realtime;

/// <summary>
/// Mapped at <c>/hubs/game</c>. After <c>JoinGame(gameId)</c> a client receives a <c>GameChanged</c> push with the
/// public view whenever a command on that game commits, and fetches its own cards with
/// <c>GET /api/games/{id}?playerId=N</c> (see <see cref="GameChangedHandler"/>). The one thing a client says here is a
/// quick reaction (<see cref="React"/>): ephemeral, relayed to the group, never stored; and a learner alone with bots may
/// hold them while they read the coach (<see cref="HoldForLesson"/>): in memory, never stored.
/// </summary>
public sealed class GameHub(IDocumentStore store, ReactionThrottle throttle, LessonHolds holds) : Hub
{
  public static string GroupFor(int gameId) => $"game-{gameId}";

  public Task JoinGame(int gameId) => Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(gameId));

  /// <summary>
  /// A seated person's quick reaction (<see cref="QuickReactions"/>): only a known reaction id, only with the seat's
  /// token (the same rule as <c>SeatGuard</c>), at most one per seat per <see cref="QuickReactions.Gap"/>. Sent to the
  /// game's group as one <see cref="ReactionSent"/>, with a bot's occasional answer; nothing is stored or logged.
  /// </summary>
  public async Task<ReactOutcome> React(int gameId, int playerId, string? seatToken, string reaction)
  {
    if (!QuickReactions.IsKnown(reaction))
      return ReactOutcome.UnknownReaction;

    HossGame? game;
    await using (var session = store.QuerySession())
      game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), Context.ConnectionAborted);
    if (game?.Player(new PlayerId(playerId)) is not { Bot: null, Left: false } seat)
      return ReactOutcome.NotSeated;
    if (!seat.Proves(seatToken))
      return ReactOutcome.SeatTokenRequired;
    if (!throttle.TryTake(gameId, seat.Seat.Number))
      return ReactOutcome.TooSoon;

    var sent = new ReactionSent(gameId, seat.Seat.Number, reaction, BotReplies.For(game, seat.Seat, reaction));
    await Clients.Group(GroupFor(gameId)).SendAsync(QuickReactions.ReactedMethod, sent, Context.ConnectionAborted);
    return ReactOutcome.Sent;
  }

  /// <summary>
  /// LEARN TO PLAY's lesson hold (<see cref="LessonHold"/>): <paramref name="hold"/> true keeps the game's bots waiting
  /// while the learner reads, false lets them go on. Only the one person at a table of bots, with the seat's token
  /// (<see cref="LessonHolds.Check"/>); held in memory for at most <see cref="LessonHold.Longest"/>, never stored or logged.
  /// </summary>
  public async Task<LessonHoldOutcome> HoldForLesson(int gameId, int playerId, string? seatToken, bool hold)
  {
    HossGame? game;
    await using (var session = store.QuerySession())
      game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), Context.ConnectionAborted);
    if (LessonHolds.Check(game, new PlayerId(playerId), seatToken) is not LessonHoldOutcome.Held and var refused)
      return refused;

    if (!hold)
    {
      holds.Release(gameId);
      return LessonHoldOutcome.Released;
    }
    holds.Hold(gameId);
    return LessonHoldOutcome.Held;
  }
}
