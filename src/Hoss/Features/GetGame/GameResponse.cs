using Hoss.Domain;

namespace Hoss.Features.GetGame;

/// <summary>
/// One viewer's view of the game: <see cref="Hand"/> holds the viewer's own cards and nothing else; every
/// seat shows only how many cards it holds. Without a viewer the hand is empty.
/// </summary>
public record GameResponse(int GameId, IReadOnlyList<PlayerView> Players, bool EveryoneReady, IReadOnlyList<Card> Hand)
{
  public GameStage Stage { get; init; }

  public int HandNumber { get; init; }

  public int? Dealer { get; init; }

  public int? CurrentSeat { get; init; }

  public IReadOnlyList<BidView> Bids { get; init; } = [];

  public BidView? WinningBid { get; init; }

  public ScoresView Scores { get; init; } = new(0, 0);

  /// <summary>The seat playing alone this hand (Hoss or Double Hoss), or null.</summary>
  public int? LoneSeat { get; init; }

  /// <summary>The lone player's partner, who sits out this hand, or null.</summary>
  public int? SittingOut { get; init; }
}

public record PlayerView(int PlayerId, string Name, Team Team, int Seat, bool Ready, int Cards);

public record BidView(int PlayerId, int Seat, Bid Bid);

public record ScoresView(int NorthSouth, int EastWest);
