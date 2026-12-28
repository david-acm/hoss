using Hoss.Domain;
using Microsoft.Extensions.Logging;
using Polecat;
using Polecat.Services;
using static Hoss.Domain.HossEvents;

namespace Hoss.Telemetry;

/// <summary>
/// One structured log line per game milestone (created, a person joined, a bot seated, a hand dealt and scored, won, a
/// rematch, a player left or returned, a stand-in bot or a lobby bot at a new level) and per feedback sent, written after the
/// events commit. A Polecat session listener sees every append — a request's or a bot's — in one place, so no
/// slice has to remember to log. Properties only (<c>GameId</c>, <c>Seat</c>, ...): never a player's name. The visit a line
/// belongs to (<see cref="VisitScope"/>) is stamped on by the telemetry's log processor; feedback names its own.
/// </summary>
public sealed partial class GameMilestones(ILogger<GameMilestones> log) : IDocumentSessionListener
{
  public Task BeforeSaveChangesAsync(IDocumentSession session, CancellationToken token) => Task.CompletedTask;

  public Task AfterCommitAsync(IDocumentSession session, IChangeSet commit, CancellationToken token)
  {
    foreach (var e in commit.GetEvents())
      if (e.StreamKey is { } streamKey)
        Log(streamKey, e.Data);
    return Task.CompletedTask;
  }

  /// <summary>Logs <paramref name="data"/> if it is a milestone of the stream <paramref name="streamKey"/>.</summary>
  public void Log(string streamKey, object data)
  {
    switch (data)
    {
      case V1.GameCreated created:
        Created(log, created.GameId.Value, nameof(V1.GameCreated));
        break;
      case V1.PlayerJoined joined:   // never the name the player typed
        Joined(log, GameIdOf(streamKey), "PlayerJoined", joined.Seat.Number, joined.Team);
        break;
      case V2.PlayerJoinedV2 joined:   // never the name, never the seat token's hash
        Joined(log, GameIdOf(streamKey), "PlayerJoined", joined.Seat.Number, joined.Team);
        break;
      case V1.HandDealt dealt:   // never the cards
        Dealt(log, GameIdOf(streamKey), nameof(V1.HandDealt), dealt.HandNumber, dealt.Dealer.Number);
        break;
      case V1.HandScored scored:
        Scored(log, GameIdOf(streamKey), nameof(V1.HandScored), scored.Team, scored.Points);
        break;
      case V1.RematchStarted rematch:
        Rematch(log, GameIdOf(streamKey), nameof(V1.RematchStarted), rematch.NewGameId.Value);
        break;
      case V1.BotTookSeat standIn:
        StandIn(log, GameIdOf(streamKey), nameof(V1.BotTookSeat), standIn.Seat.Number, standIn.Level);
        break;
      case V1.PlayerReturned returned:
        Returned(log, GameIdOf(streamKey), nameof(V1.PlayerReturned), returned.Seat.Number);
        break;
      case V1.GameWon won:
        Won(log, GameIdOf(streamKey), nameof(V1.GameWon), won.Team);
        break;
      case V1.BotSeated bot:
        BotSeated(log, GameIdOf(streamKey), nameof(V1.BotSeated), bot.Seat.Number, bot.Level);
        break;
      case V1.PlayerLeft left:
        Left(log, GameIdOf(streamKey), nameof(V1.PlayerLeft), left.Seat.Number);
        break;
      case FeedbackEvents.V1.FeedbackSubmitted feedback:   // its own stream; never the text the player typed
        Feedback(log, nameof(FeedbackEvents.V1.FeedbackSubmitted), feedback.Category, feedback.GameId, feedback.Stage, feedback.FeedbackId, null);
        break;
      case FeedbackEvents.V2.FeedbackSubmittedV2 feedback:   // the same line, with the visit it was sent from
        Feedback(log, nameof(FeedbackEvents.V1.FeedbackSubmitted), feedback.Category, feedback.GameId, feedback.Stage, feedback.FeedbackId,
          feedback.VisitId);
        break;
    }
  }

  private static int GameIdOf(string streamKey) => int.Parse(streamKey.AsSpan(streamKey.IndexOf('-') + 1));

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone}")]
  private static partial void Created(ILogger logger, int gameId, string milestone);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone}, seat {Seat} on {Team}")]
  private static partial void Joined(ILogger logger, int gameId, string milestone, int seat, Team team);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone} {HandNumber} by seat {Dealer}")]
  private static partial void Dealt(ILogger logger, int gameId, string milestone, int handNumber, int dealer);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone}, {Points} to {Team}")]
  private static partial void Scored(ILogger logger, int gameId, string milestone, Team team, int points);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone} as game {NewGameId}")]
  private static partial void Rematch(ILogger logger, int gameId, string milestone, int newGameId);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone}, {Level} on seat {Seat}")]
  private static partial void StandIn(ILogger logger, int gameId, string milestone, int seat, BotLevel level);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone} to seat {Seat}")]
  private static partial void Returned(ILogger logger, int gameId, string milestone, int seat);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone} by {Team}")]
  private static partial void Won(ILogger logger, int gameId, string milestone, Team team);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone}, {Level} on seat {Seat}")]
  private static partial void BotSeated(ILogger logger, int gameId, string milestone, int seat, BotLevel level);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone} from seat {Seat}")]
  private static partial void Left(ILogger logger, int gameId, string milestone, int seat);

  [LoggerMessage(Level = LogLevel.Information, Message = "{Milestone}: {Category} (game {GameId}, {Stage}) as {FeedbackId} in visit {VisitId}")]
  private static partial void Feedback(ILogger logger, string milestone, FeedbackCategory category, int? gameId, GameStage? stage, Guid feedbackId,
    Guid? visitId);
}
