using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>How much a moment matters to the viewer's team: the rungs of the feedback ladder (docs/sound-and-haptics.md).</summary>
public enum Tier
{
  /// <summary>A trick: your team took one, or they took one that hurts.</summary>
  Trick,

  /// <summary>Someone bid Hoss: anticipation, not a verdict.</summary>
  Hoss,

  /// <summary>An opponent overcalled a Hoss: anticipation, a notch more.</summary>
  DoubleHoss,

  /// <summary>A hand: your team made its bid or set theirs, or was set.</summary>
  Hand,

  /// <summary>A big hand: a Hoss or Double Hoss made or set, or the lead swinging from one team to the other.</summary>
  Big,

  /// <summary>The game.</summary>
  Game,
}

/// <summary>Whose good it is: the viewer's team's (wins rise) or not (losses fall).</summary>
public enum Side
{
  Good,
  Bad,
}

/// <summary>
/// A moment of the table on the feedback ladder, from the viewer's team's side (bots and people alike: a bot partner's
/// trick is your team's). Read from the view before and after a change, like the reactions; a spectator gets none.
/// </summary>
public sealed record Impact(Tier Tier, Side Side)
{
  /// <summary>The change's one verdict: the game over the hand, the hand over its last trick, a Hoss bid, a trick.</summary>
  public static Impact? For(TableView? before, TableView after)
  {
    if (!Comparable(before, after))
      return null;

    if (after.Stage == GameStage.Finished && before!.Stage != GameStage.Finished && after.Game.Winner is { } winner)
      return new(Tier.Game, winner == after.Us ? Side.Good : Side.Bad);
    if (after.Game.LastHand is { } hand && hand.HandNumber != before!.Game.LastHand?.HandNumber)
      return OfHand(before, after, hand);
    return OfBids(before!.Game, after.Game) ?? OfTrick(before, after);
  }

  /// <summary>The trick just taken, if it matters to the viewer: every trick your team takes, and one they take that hurts.</summary>
  public static Impact? OfTrick(TableView? before, TableView after)
  {
    if (!Comparable(before, after) || !TrickTaken(before!, after))
      return null;

    var trick = after.Game.LastTrick!;
    if (new Seat(trick.WonBy!.Value).Team == after.Us)
      return new(Tier.Trick, Side.Good);

    // A trick they take hurts when your team holds the bid (it needs them), or when it was your ace or king they trumped.
    var bid = after.Game.WinningBid ?? after.Game.LastHand?.WinningBid;
    var needed = bid is not null && new Seat(bid.Seat).Team == after.Us;
    var robbed = Reactions.Detect(before, after).Any(r => r.Kind == ReactionKind.TrumpedVictim && r.Seat == after.MySeat);
    return needed || robbed ? new(Tier.Trick, Side.Bad) : null;
  }

  /// <summary>
  /// A Hoss or Double Hoss hand made or set, or the lead swinging, is big; otherwise your team made its bid or set
  /// theirs (good) or was set (bad); them making theirs is no worse than a lost trick (the defenders score nothing).
  /// </summary>
  private static Impact OfHand(TableView before, TableView after, HandResultView hand)
  {
    var ours = hand.BiddingTeam == after.Us;
    var made = hand.Points >= 0;
    if (hand.WinningBid.Bid is Bid.Hoss or Bid.DoubleHoss)
      return new(Tier.Big, ours == made ? Side.Good : Side.Bad);

    var lead = Math.Sign(before.ScoreUs - before.ScoreThem);
    var now = Math.Sign(after.ScoreUs - after.ScoreThem);
    if (lead != 0 && now != 0 && lead != now)
      return new(Tier.Big, now > 0 ? Side.Good : Side.Bad);

    return ours ? new(Tier.Hand, made ? Side.Good : Side.Bad)
      : made ? new(Tier.Trick, Side.Bad)
      : new(Tier.Hand, Side.Good);
  }

  /// <summary>A Hoss (or Double Hoss) among the bids just placed in this hand.</summary>
  private static Impact? OfBids(GameResponse before, GameResponse after)
  {
    if (before.HandNumber != after.HandNumber || after.Bids.Count <= before.Bids.Count)
      return null;
    var placed = after.Bids.Skip(before.Bids.Count).Select(b => b.Bid).ToList();
    return placed.Contains(Bid.DoubleHoss) ? new(Tier.DoubleHoss, Side.Good)
      : placed.Contains(Bid.Hoss) ? new(Tier.Hoss, Side.Good)
      : null;
  }

  /// <summary>A trick taken in the hand on screen (not a hand the page never saw, nor the same trick read again).</summary>
  internal static bool TrickTaken(TableView before, TableView after) =>
    before.Game.HandNumber == after.Game.HandNumber
    && after.Game.LastTrick is { WonBy: not null, Plays.Count: > 0 } now
    && !(before.Game.LastTrick is { } was && was.Leader == now.Leader && was.WonBy == now.WonBy && was.Plays.SequenceEqual(now.Plays));

  /// <summary>Two views of the same game from the same seat, the viewer seated, and something changed.</summary>
  private static bool Comparable(TableView? before, TableView after) =>
    before is not null && after.Seated && !ReferenceEquals(before.Game, after.Game)
    && before.Game.GameId == after.Game.GameId && before.MySeat == after.MySeat;
}
