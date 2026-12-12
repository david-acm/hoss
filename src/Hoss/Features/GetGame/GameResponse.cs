using Hoss.Domain;

namespace Hoss.Features.GetGame;

public record GameResponse(int GameId, IReadOnlyList<PlayerView> Players, bool EveryoneReady)
{
  public GameStage Stage { get; init; }

  public int HandNumber { get; init; }

  public int? Dealer { get; init; }

  public int? CurrentSeat { get; init; }

  public IReadOnlyList<HandView> Hands { get; init; } = [];

  public IReadOnlyList<BidView> Bids { get; init; } = [];

  public BidView? WinningBid { get; init; }

  public ScoresView Scores { get; init; } = new(0, 0);
}

public record PlayerView(int PlayerId, string Name, Team Team, int Seat, bool Ready);

public record HandView(int PlayerId, int Seat, IReadOnlyList<Card> Cards);

public record BidView(int PlayerId, int Seat, Bid Bid);

public record ScoresView(int NorthSouth, int EastWest);
