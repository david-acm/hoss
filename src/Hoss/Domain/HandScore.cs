namespace Hoss.Domain;

/// <summary>
/// What a finished hand is worth (rules 1, 2, 3 and 5). Only the bidding team scores: a made bid scores
/// the tricks taken, a set scores −bid; a Hoss (12) or Double Hoss (24) scores +bid for all six tricks,
/// otherwise −bid. Defenders score 0.
/// </summary>
public sealed record HandScore(Team BiddingTeam, int Points)
{
  public const int TricksPerHand = 6;
  public const int HossBid = 12;
  public const int DoubleHossBid = 24;

  /// <param name="bid">1–6, <see cref="HossBid"/> or <see cref="DoubleHossBid"/>.</param>
  /// <param name="tricksTaken">Tricks the bidding side took, 0–6.</param>
  public static HandScore For(Team biddingTeam, int bid, int tricksTaken) => throw new NotImplementedException();

  /// <summary>The points <paramref name="team"/> gets from this hand: <see cref="Points"/> for the bidders, 0 for the defenders.</summary>
  public int PointsFor(Team team) => throw new NotImplementedException();
}

/// <summary>Running totals. The first team to <see cref="WinningScore"/> or more wins (rule 9); totals may go negative.</summary>
public sealed record GameScore(int NorthSouth, int EastWest)
{
  public const int WinningScore = 31;

  public static GameScore Zero { get; } = new(0, 0);

  public int For(Team team) => throw new NotImplementedException();

  public GameScore Add(HandScore hand) => throw new NotImplementedException();

  /// <summary>The team at or over <see cref="WinningScore"/>, or null while the game goes on.</summary>
  public Team? Winner => throw new NotImplementedException();

  public bool IsOver => throw new NotImplementedException();
}
