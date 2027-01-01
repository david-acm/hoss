using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.LeaveGame;
using Hoss.Features.Lessons;
using Hoss.Features.QuickReactions;
using Hoss.Features.SummaryReady;
using Hoss.Telemetry;
using Microsoft.AspNetCore.SignalR;
using Polecat;

namespace Hoss.Realtime;

/// <summary>
/// Mapped at <c>/hubs/game</c>. After <c>JoinGame(gameId)</c> a client receives a <c>GameChanged</c> push with the
/// public view whenever a command on that game commits, and fetches its own cards with
/// <c>GET /api/games/{id}?playerId=N</c> (see <see cref="GameChangedHandler"/>). The one thing a client says here is a
/// quick reaction (<see cref="React"/>): ephemeral, relayed to the group, never stored; a learner alone with bots may
/// hold them while they read the coach (<see cref="HoldForLesson"/>): in memory, never stored; and a seated player's page says
/// whether it is on screen (<see cref="PageShown"/>): away too long counts as leaving the game.
/// </summary>
public sealed class GameHub(IDocumentStore store, ReactionThrottle throttle, LessonHolds holds, SummaryReadiness readiness, HubMetrics metrics, AwaySeats away, OpenPages pages) : Hub
{
  public static string GroupFor(int gameId) => $"game-{gameId}";

  /// <summary>Counts the connection in <c>hoss.hub.connections</c> (<see cref="HubMetrics"/>).</summary>
  public override async Task OnConnectedAsync()
  {
    await base.OnConnectedAsync();
    metrics.Connected();
  }

  /// <summary>SignalR calls this only for a connection whose <see cref="OnConnectedAsync"/> completed.</summary>
  public override Task OnDisconnectedAsync(Exception? exception)
  {
    metrics.Disconnected();
    away.Closed(Context.ConnectionId);
    pages.Closed(Context.ConnectionId);
    return base.OnDisconnectedAsync(exception);
  }

  public Task JoinGame(int gameId)
  {
    pages.Opened(Context.ConnectionId);
    if (Context.ConnectionAborted.IsCancellationRequested)
      pages.Closed(Context.ConnectionId);   // it ended meanwhile: OnDisconnectedAsync may have run already
    return Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(gameId));
  }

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

  /// <summary>
  /// Ephemeral hand-summary dismiss (<see cref="SummaryReady"/>): records that a seated human closed the hand summary
  /// for <paramref name="handNumber"/>. Once all waiting seated humans have dismissed, wakes a waiting bot dealer
  /// immediately and notifies the table group (<see cref="SummaryReady.ReadyMethod"/>) so a human dealer's NEXT HAND
  /// button unlocks early.
  /// </summary>
  public async Task<SummaryDismissOutcome> DismissHandSummary(int gameId, int playerId, string? seatToken, int handNumber)
  {
    HossGame? game;
    await using (var session = store.QuerySession())
      game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), Context.ConnectionAborted);

    var outcome = readiness.RecordDismiss(game, new PlayerId(playerId), seatToken, handNumber);
    if (outcome == SummaryDismissOutcome.AllReady)
      await Clients.Group(GroupFor(gameId)).SendAsync(SummaryReady.ReadyMethod, new SummaryReadyNotice(gameId, handNumber), Context.ConnectionAborted);
    return outcome;
  }

  /// <summary>
  /// A seated player's page is on screen, or no longer is (<see cref="Features.LeaveGame.PageShown"/>, docs/away.md). Only with the
  /// seat's token, checked the first time a connection speaks for the seat. In memory (<see cref="AwaySeats"/>), never logged.
  /// </summary>
  public async Task<PageShownOutcome> PageShown(int gameId, int playerId, string? seatToken, bool shown)
  {
    pages.Say(Context.ConnectionId, shown);
    var player = new PlayerId(playerId);
    if (!away.Knows(Context.ConnectionId, gameId, player))
    {
      HossGame? game;
      await using (var session = store.QuerySession())
        game = await session.LoadAsync<HossGame>(GameId.StreamKeyFor(gameId), Context.ConnectionAborted);
      if (game?.Player(player) is not { } seat || seat is { Bot: not null, Left: false })
        return PageShownOutcome.NotSeated;
      if (!seat.Proves(seatToken))
        return PageShownOutcome.SeatTokenRequired;
    }

    await away.Show(Context.ConnectionId, gameId, player, shown);
    if (Context.ConnectionAborted.IsCancellationRequested)
      away.Closed(Context.ConnectionId);   // it ended while the seat was looked up: OnDisconnectedAsync may have run already
    return PageShownOutcome.Noted;
  }
}
