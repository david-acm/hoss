using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// The one-time peek of the quick reactions (Pages/Game, <see cref="ReactionHintMemory"/>): early in the first game on a
/// device where the player can react, the fan opens a little by itself, a few reactions in it, then tucks back into the
/// badge. No words: it only shows that the badge opens something. It waits for a calm moment, which this decides from the
/// table alone (the page adds what only it knows: no summary, no shout, nothing moving, nothing open).
/// </summary>
public static class ReactionHint
{
  /// <summary>How long the table stays calm before the fan peeks.</summary>
  public static readonly TimeSpan Wait = TimeSpan.FromSeconds(2.5);

  /// <summary>How long the peek lasts, opening and tucking back included.</summary>
  public static readonly TimeSpan Hold = TimeSpan.FromSeconds(1.5);

  /// <summary>How many of the reactions the peek shows.</summary>
  public const int Chips = 3;

  /// <summary>
  /// A calm moment at the table: a seated player in trick play, a trick already collected, the table waiting on another
  /// seat. Never on your move, never before the first trick, never for someone watching or away from their seat (not
  /// <see cref="TableView.Seated"/>).
  /// </summary>
  public static bool Calm(TableView view) =>
    view is { Seated: true, IsMyMove: false, Stage: GameStage.Playing } && view.Game.LastTrick is not null;

  /// <summary>Where the peek is on this device, for the badge's <c>data-peek</c> (null before storage was read).</summary>
  public static string? Attribute(ReactionPeek peek) => peek switch
  {
    ReactionPeek.Due => "due",
    ReactionPeek.Now => "now",
    ReactionPeek.Seen => "seen",
    _ => null,
  };
}

/// <summary>The one-time peek on this device: not read yet, still to come, showing now, or seen.</summary>
public enum ReactionPeek
{
  Unknown,
  Due,
  Now,
  Seen,
}
