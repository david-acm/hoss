namespace Hoss.Domain;

/// <summary>The cards one seat holds.</summary>
public sealed record SeatHand(Seat Seat, IReadOnlyList<Card> Cards);

/// <summary>A bid made this hand, in bidding order.</summary>
public sealed record PlacedBid(PlayerId PlayerId, Seat Seat, Bid Bid);

/// <summary>Game totals per team. They start at 0 and may go negative.</summary>
public sealed record Scores(int NorthSouth, int EastWest)
{
  public static Scores Zero { get; } = new(0, 0);

  public int Of(Team team) => team == Team.NorthSouth ? NorthSouth : EastWest;
}
