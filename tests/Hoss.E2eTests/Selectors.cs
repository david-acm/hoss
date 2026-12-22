namespace Hoss.E2eTests;

/// <summary>Selectors more than one test needs, kept in one place so a near miss is not copied again.</summary>
public static class Selectors
{
  /// <summary>
  /// The cards in the viewer's hand, and only the cards: a card's tag, note and hint have test ids that start with
  /// <c>card-</c> too (<c>card-tag</c> on the suggested gift of GIVE A CARD TO …), so <c>[data-testid^=card-]</c>
  /// alone counts them as cards (#330, #387).
  /// </summary>
  public const string HandCards = "[data-testid=hand] .playing-card[data-testid^=card-]";
}
