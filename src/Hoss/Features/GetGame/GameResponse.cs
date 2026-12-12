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

  /// <summary>The trump this hand, once named.</summary>
  public Suit? Trump { get; init; }

  /// <summary>The trick in progress (null outside play).</summary>
  public TrickView? CurrentTrick { get; init; }

  /// <summary>The last completed trick of this hand, with who took it.</summary>
  public TrickView? LastTrick { get; init; }

  /// <summary>Tricks each team has taken this hand (each seat's count is on <see cref="PlayerView.Tricks"/>).</summary>
  public TricksView TricksTaken { get; init; } = new(0, 0);

  /// <summary>The team that won the game, once it is over.</summary>
  public Team? Winner { get; init; }
}

public record PlayerView(int PlayerId, string Name, Team Team, int Seat, bool Ready, int Cards)
{
  /// <summary>Tricks this seat has taken this hand.</summary>
  public int Tricks { get; init; }
}

public record PlayView(int Seat, Card Card);

public record TrickView(int Leader, IReadOnlyList<PlayView> Plays, int? WonBy);

public record TricksView(int NorthSouth, int EastWest);

public record BidView(int PlayerId, int Seat, Bid Bid);

public record ScoresView(int NorthSouth, int EastWest);
