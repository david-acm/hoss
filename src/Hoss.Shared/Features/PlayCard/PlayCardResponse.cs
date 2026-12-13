using Hoss.Domain;

namespace Hoss.Features.PlayCard;

/// <summary>
/// The card, and where the game stands after it: who plays next (null once the game is won), who took the
/// trick if it completed, the hand's points if it ended, the totals and the winner if the game is over.
/// </summary>
public record PlayCardResponse(
  int GameId, int PlayerId, Card Card, GameStage Stage, int? CurrentSeat,
  int? TrickWonBy, int? HandPoints, int NorthSouth, int EastWest, Team? Winner);
