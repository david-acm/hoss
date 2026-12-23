using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>
/// How the table feels (issue 372, docs/sound-and-haptics.md#thrilling-moments): hoss-music.js muffles the tune it plays
/// (a low-pass, never louder) and hoss-feedback.js beats a heartbeat with it.
/// </summary>
public enum Mood
{
  /// <summary>The tune as it is.</summary>
  Calm,

  /// <summary>A lone hand called: the tune a little muffled, a few heartbeats.</summary>
  Hoss,

  /// <summary>A Double Hoss called: muffled a little more, a few more heartbeats.</summary>
  DoubleHoss,

  /// <summary>The last trick with the hand still in the balance: the tune deeply muffled, the heartbeat quickening.</summary>
  Brink,

  /// <summary>The card that decided the hand has landed: still muffled, the heart stopped, until the result.</summary>
  Hush,
}

/// <summary>The music shifting to <see cref="Mood"/>, <see cref="At"/> after the change is on screen.</summary>
public sealed record Shift(Mood Mood, TimeSpan At);

/// <summary>
/// The table's thrilling moments (issue 372), read from one view: a lone hand under way, and the last trick on the line.
/// <see cref="TableCues"/> compares the moods of the view before and after a change and shifts the music when they differ.
/// </summary>
public static class Thrill
{
  /// <summary>
  /// The music's mood for a table: <see cref="Mood.Brink"/> on the last trick on the line, <see cref="Mood.Hoss"/> or
  /// <see cref="Mood.DoubleHoss"/> from the call until the lone hand is over, otherwise <see cref="Mood.Calm"/>.
  /// </summary>
  public static Mood MoodOf(TableView view)
  {
    var game = view.Game;
    if (view.Stage is GameStage.Bidding)
      return game.Bids.Any(b => b.Bid == Bid.DoubleHoss) ? Mood.DoubleHoss
        : game.Bids.Any(b => b.Bid == Bid.Hoss) ? Mood.Hoss
        : Mood.Calm;
    if (view.Stage is not (GameStage.SelectingTrump or GameStage.Exchanging or GameStage.Playing) || game.WinningBid is not { } won)
      return Mood.Calm;
    if (OnTheLine(view))
      return Mood.Brink;
    return won.Bid switch
    {
      Bid.DoubleHoss => Mood.DoubleHoss,
      Bid.Hoss => Mood.Hoss,
      _ => Mood.Calm,
    };
  }

  /// <summary>
  /// The hand's last trick is being played and decides it: the bidding side has not made its bid yet, so winning the
  /// trick makes it and losing it sets them. That is always so on a lone hand's sixth trick (it ends at its first lost
  /// trick), and on an ordinary hand when the bidders have one trick less than their bid.
  /// </summary>
  public static bool OnTheLine(TableView view)
  {
    var game = view.Game;
    if (view.Stage != GameStage.Playing || game.WinningBid is not { } won)
      return false;
    var played = game.TricksTaken.NorthSouth + game.TricksTaken.EastWest;
    var bidders = new Seat(won.Seat).Team == Team.NorthSouth ? game.TricksTaken.NorthSouth : game.TricksTaken.EastWest;
    return played == HandScore.TricksPerHand - 1 && bidders < Math.Min((int)won.Bid, HandScore.TricksPerHand);
  }

  /// <summary>
  /// The hand's last card was one that decided it: it ended a lone hand, or settled a hand on its last trick. Its tap
  /// becomes <see cref="Pattern.Decisive"/>.
  /// </summary>
  public static bool Decides(TableView before) => MoodOf(before) is Mood.Hoss or Mood.DoubleHoss or Mood.Brink && before.Stage == GameStage.Playing;
}
