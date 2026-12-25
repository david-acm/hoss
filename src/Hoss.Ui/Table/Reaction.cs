namespace Hoss.Ui.Table;

/// <summary>What the table is reacting to (and from which side).</summary>
public enum ReactionKind
{
  /// <summary>The seat that took a trick.</summary>
  TrickWon,

  /// <summary>An opponent of the seat that took a trick.</summary>
  TrickLost,

  /// <summary>The seat whose trump (or bar) took a trick over an ace or king of the suit asked.</summary>
  Trumped,

  /// <summary>The owner of that ace or king.</summary>
  TrumpedVictim,

  /// <summary>An opponent answering a Hoss bid.</summary>
  HossCalled,

  /// <summary>An opponent overcalled a Hoss (centre).</summary>
  DoubleHoss,

  /// <summary>The dealer had to bid after three passes.</summary>
  StuckDealer,

  /// <summary>The bidder made their bid.</summary>
  HandMade,

  /// <summary>The bidding team was set (centre).</summary>
  Set,

  /// <summary>A lone player took all six (centre).</summary>
  CleanSweep,

  /// <summary>The hand turned the game around: the other team leads now (centre).</summary>
  BigSwing,

  /// <summary>The viewer's team won the game (centre).</summary>
  GameWon,

  /// <summary>The viewer's team lost the game (centre).</summary>
  GameLost,

  /// <summary>A quick reaction a seat chose to say (or a bot's answer to one): the QuickReactions feature.</summary>
  Quick,

  /// <summary>A seat trumped a suit led that it has none of: "I don't have a ♠!".</summary>
  Void,
}

/// <summary>How it is said: drives the bubble's colour.</summary>
public enum ReactionMood
{
  Cheer,
  Groan,
  Tease,
  Wow,
}

/// <summary>
/// One short exclamation from the table: said by a seat (<paramref name="Seat"/>), or a centre-stage burst
/// when <paramref name="Seat"/> is null.
/// </summary>
public sealed record Reaction(ReactionKind Kind, int? Seat, ReactionMood Mood, Shout Shout)
{
  /// <summary>What the bubble shows.</summary>
  public string Text => Shout.Text;

  public bool Centre => Seat is null;

  /// <summary>Said as a hand is scored or the game ends, while the hand summary (or the game-won screen) comes up.</summary>
  public bool EndsHand => Kind is ReactionKind.Set or ReactionKind.CleanSweep or ReactionKind.BigSwing
    or ReactionKind.GameWon or ReactionKind.GameLost;

  /// <summary>Bigger moments win: one bubble per seat, one burst in the centre, and a burst hushes the seats.</summary>
  public int Priority => Kind switch
  {
    ReactionKind.GameWon or ReactionKind.GameLost => 100,
    ReactionKind.CleanSweep => 90,
    ReactionKind.DoubleHoss => 85,
    ReactionKind.Set => 80,
    ReactionKind.BigSwing => 70,
    ReactionKind.HossCalled => 60,
    ReactionKind.StuckDealer => 50,
    ReactionKind.HandMade => 40,
    ReactionKind.Void => 35,   // above a trick's word; against the trumped cheer it is a coin toss (Reactions.Loudest)
    ReactionKind.Trumped or ReactionKind.TrumpedVictim => 30,
    _ => 20,
  };
}
