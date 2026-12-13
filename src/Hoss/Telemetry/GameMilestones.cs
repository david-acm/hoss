using Hoss.Domain;
using Microsoft.Extensions.Logging;
using Polecat;
using Polecat.Services;
using static Hoss.Domain.HossEvents;

namespace Hoss.Telemetry;

/// <summary>
/// One structured log line per game milestone (created, won, a bot seated, a player left) and per feedback sent, written after the
/// events commit. A Polecat session listener sees every append — a request's or a bot's — in one place, so no
/// slice has to remember to log. Properties only (<c>GameId</c>, <c>Seat</c>, ...): never a player's name.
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
        Feedback(log, nameof(FeedbackEvents.V1.FeedbackSubmitted), feedback.Category, feedback.GameId, feedback.Stage);
        break;
    }
  }

  private static int GameIdOf(string streamKey) => int.Parse(streamKey.AsSpan(streamKey.IndexOf('-') + 1));

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone}")]
  private static partial void Created(ILogger logger, int gameId, string milestone);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone} by {Team}")]
  private static partial void Won(ILogger logger, int gameId, string milestone, Team team);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone}, {Level} on seat {Seat}")]
  private static partial void BotSeated(ILogger logger, int gameId, string milestone, int seat, BotLevel level);

  [LoggerMessage(Level = LogLevel.Information, Message = "Game {GameId}: {Milestone} from seat {Seat}")]
  private static partial void Left(ILogger logger, int gameId, string milestone, int seat);

  [LoggerMessage(Level = LogLevel.Information, Message = "{Milestone}: {Category} (game {GameId}, {Stage})")]
  private static partial void Feedback(ILogger logger, string milestone, FeedbackCategory category, int? gameId, GameStage? stage);
}
