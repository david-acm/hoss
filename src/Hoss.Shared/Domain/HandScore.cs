namespace Hoss.Domain;

/// <summary>
/// What a finished hand is worth (rules 1, 2, 3 and 5). Only the bidding team scores: a made bid scores
/// the tricks taken, a set scores −bid; a Hoss (12) or Double Hoss (24) scores +bid for all six tricks,
/// otherwise −bid. A hand is over as soon as the bidding team is set (decision 12). Defenders score 0.
/// </summary>
public sealed record HandScore(Team BiddingTeam, int Points)
{
  public const int TricksPerHand = 6;
  public const int HossBid = 12;
  public const int DoubleHossBid = 24;

  /// <param name="bid">1–6, <see cref="HossBid"/> or <see cref="DoubleHossBid"/>.</param>
  /// <param name="tricksTaken">Tricks the bidding side took, 0–6.</param>
  public static HandScore For(Team biddingTeam, int bid, int tricksTaken)
  {
    if (bid is not (>= 1 and <= TricksPerHand or HossBid or DoubleHossBid))
      throw new ArgumentOutOfRangeException(nameof(bid), bid, "A bid is 1–6, Hoss (12) or Double Hoss (24).");
    ArgumentOutOfRangeException.ThrowIfNegative(tricksTaken);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(tricksTaken, TricksPerHand);

    var goingAlone = bid > TricksPerHand;
    var points = goingAlone
      ? (tricksTaken == TricksPerHand ? bid : -bid)
      : (tricksTaken >= bid ? tricksTaken : -bid);
    return new(biddingTeam, points);
  }

  /// <summary>
  /// Whether the hand ends after <paramref name="tricksPlayed"/> tricks, of which the bidding side took
  /// <paramref name="tricksTaken"/>: after the sixth, or as soon as the bidding side can no longer make its
  /// bid — the defenders have taken more than six minus the bid (decision 12). A Hoss or Double Hoss needs all
  /// six, so it ends at the first trick the defenders take. A side that has made its bid plays on: extra
  /// tricks count (decision 3).
  /// </summary>
  public static bool IsOver(int bid, int tricksPlayed, int tricksTaken) =>
    tricksPlayed >= TricksPerHand || tricksPlayed - tricksTaken > TricksPerHand - Math.Min(bid, TricksPerHand);

  /// <summary>The points <paramref name="team"/> gets from this hand: <see cref="Points"/> for the bidders, 0 for the defenders.</summary>
  public int PointsFor(Team team) => team == BiddingTeam ? Points : 0;
}

/// <summary>Running totals. The first team to <see cref="WinningScore"/> or more wins (rule 9); totals may go negative.</summary>
public sealed record GameScore(int NorthSouth, int EastWest)
{
  public const int WinningScore = 31;

  public static GameScore Zero { get; } = new(0, 0);

  public int For(Team team) => team == Team.NorthSouth ? NorthSouth : EastWest;

  public GameScore Add(HandScore hand) =>
    new(NorthSouth + hand.PointsFor(Team.NorthSouth), EastWest + hand.PointsFor(Team.EastWest));

  /// <summary>The team at or over <see cref="WinningScore"/>, or null while the game goes on.</summary>
  public Team? Winner => NorthSouth >= WinningScore ? Team.NorthSouth
    : EastWest >= WinningScore ? Team.EastWest
    : null;

  public bool IsOver => Winner is not null;
}
