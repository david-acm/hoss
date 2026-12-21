using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// When the newcomer pairing reveal (issue 337) should run on the table: only for a seated player at a full
/// four-player table at the very start of a game (no scored hand yet), either on a fresh ReadyToDeal table
/// (hand 0) or right after arriving from the lobby or landing page (justStarted, even if a bot dealer already
/// dealt hand 1 into Bidding). Pure.
/// </summary>
public static class PairingRevealRule
{
  /// <summary>Fallback dismissal time when no browser JS animation runs (e.g. unit tests or lost JS).</summary>
  public static TimeSpan FallbackDuration { get; } = TimeSpan.FromMilliseconds(2200);

  public static bool Eligible(TableView view, bool justStarted) =>
    view.Seated
    && view.Game.Players.Count == Seat.Count
    && view.Game.LastHand is null
    && ((view.Stage == GameStage.ReadyToDeal && view.Game.HandNumber == 0)
        || (justStarted && view.Stage is GameStage.ReadyToDeal or GameStage.Bidding && view.Game.HandNumber <= 1));
}
