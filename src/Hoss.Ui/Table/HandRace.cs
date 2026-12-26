using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// The hand as a race for its six tricks, from the viewer's side: <paramref name="Ours"/> (the viewer's team won the bid),
/// the <paramref name="Bid"/>, and the tricks each team has taken. One line ends it for both: the bidders fill up to it,
/// and the defenders set them by crossing it. It only counts what the server sent (the bid and the tricks); when a hand is
/// over, and what it scores, stays with the server.
/// </summary>
public sealed record HandRace(bool Ours, Bid Bid, int Us, int Them)
{
  public const int Tricks = HandScore.TricksPerHand;

  /// <summary>The tricks the bidders need: their bid, or all six for a Hoss or a Double Hoss.</summary>
  public int Goal => Math.Min((int)Bid, Tricks);

  /// <summary>Where the line stands, in tricks from our end of the bar (ours fill from it, theirs from the other end).</summary>
  public int Line => Ours ? Goal : Tricks - Goal;

  /// <summary>The bidders have their bid; every trick past the line is one more point.</summary>
  public bool Made => (Ours ? Us : Them) >= Goal;

  /// <summary>The defenders have crossed the line: the bid can no longer be made.</summary>
  public bool Set => (Ours ? Them : Us) > Tricks - Goal;

  /// <summary>The tricks the bidders still need.</summary>
  public int More => Math.Max(0, Goal - (Ours ? Us : Them));

  /// <summary>The tricks still to be played.</summary>
  public int Left => Tricks - Us - Them;
}
