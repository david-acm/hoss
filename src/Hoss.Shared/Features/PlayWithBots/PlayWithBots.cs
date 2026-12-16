using Hoss.Domain;

namespace Hoss.Features.PlayWithBots;

/// <summary>
/// One call to a table of bots (docs/decisions/0010-server-sends-results.md): a new game with <paramref name="Name"/> seated
/// on <paramref name="Team"/>, a <paramref name="Level"/> bot as partner and two on the other team, everyone ready. With
/// <paramref name="Learn"/> it is LEARN TO PLAY's table, whatever the level and team say: Easy bots, the learner on East-West,
/// so on seat 1, which deals the first hand and makes the lesson's first move theirs. Also the HTTP body. The answer is
/// <c>JoinGame</c>'s, with the seat's token.
/// </summary>
public record PlayWithBots(string Name, BotLevel Level, Team Team, bool Learn = false)
{
  public const string Route = "/api/games/with-bots";
}
