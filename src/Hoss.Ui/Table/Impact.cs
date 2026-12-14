namespace Hoss.Ui.Table;

/// <summary>How much a moment matters to the viewer's team: the rungs of the feedback ladder (docs/sound-and-haptics.md).</summary>
public enum Tier
{
  /// <summary>A trick: your team took one, or they took one that hurts.</summary>
  Trick,

  /// <summary>Someone bid Hoss: anticipation, not a verdict.</summary>
  Hoss,

  /// <summary>The dealer overcalled a Hoss: anticipation, a notch more.</summary>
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
  public static Impact? For(TableView? before, TableView after) => throw new NotImplementedException();

  /// <summary>The trick just taken, if it matters to the viewer: every trick your team takes, and one they take that hurts.</summary>
  public static Impact? OfTrick(TableView? before, TableView after) => throw new NotImplementedException();
}
