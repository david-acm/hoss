using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// When the pairing reveal (issue 337) should run on the table: for every seated player, new or returning, at a full
/// four-player table at the very start of a game (no scored hand yet), either on a fresh ReadyToDeal table
/// (hand 0) or right after arriving from the lobby or landing page (justStarted, even if a bot dealer already
/// dealt hand 1 into Bidding). Pure.
/// </summary>
public static class PairingRevealRule
{
  /// <summary>
  /// Fallback dismissal time when no browser JS animation runs (e.g. unit tests or lost JS). Well above the longest
  /// reveal the script plays at the table's 1.3 pace (wood, about 2.24 s; reduced motion, about 2.12 s), so it never
  /// cuts a running reveal short.
  /// </summary>
  public static TimeSpan FallbackDuration { get; } = TimeSpan.FromMilliseconds(3500);

  public static bool Eligible(TableView view, bool justStarted) =>
    view.Seated
    && view.Game.Players.Count == Seat.Count
    && view.Game.LastHand is null
    && ((view.Stage == GameStage.ReadyToDeal && view.Game.HandNumber == 0)
        || (justStarted && view.Stage is GameStage.ReadyToDeal or GameStage.Bidding && view.Game.HandNumber <= 1));
}
