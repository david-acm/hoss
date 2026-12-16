using Hoss.Domain;
using Hoss.Features.AddBot;
using Hoss.Features.CreateGame;
using Hoss.Features.JoinGame;
using Hoss.Features.ReadyUp;

namespace Hoss.Features.PlayWithBots;

/// <summary>
/// A table of bots in one decision, all or nothing: the same steps the app used to send one by one (create, join, a
/// partner bot, two opponents, ready up), each judged by its own slice's decider against the game folded so far, so the
/// table obeys exactly the rules of the separate calls (like <c>Features/Bots</c>, the one other place that runs other
/// slices' deciders). The first rule error stops it and nothing is kept.
/// </summary>
public static class PlayWithBotsDecider
{
  /// <summary>LEARN TO PLAY's table: Easy bots, the learner on East-West (seat 1, the first dealer).</summary>
  public const BotLevel LessonLevel = BotLevel.Easy;

  public const Team LessonTeam = Team.EastWest;

  public static IReadOnlyList<object> Decide(PlayWithBots command, GameId gameId, string seatTokenHash)
    => throw new NotImplementedException();
}
