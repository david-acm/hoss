using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>
/// Guided mode's bid hint (owner decision 2, behind the <c>BidHint</c> flag): about how many tricks your own hand takes
/// with its best trump, as the Medium bot reckons it (<see cref="HandStrength"/>). Worded as an estimate ("≈ 3 tricks if
/// ♠ is trump"), never as a bid to make; your partner's cards are not counted.
/// </summary>
public static class BidHint
{
  /// <summary>The hint for <paramref name="hand"/>, or null without cards.</summary>
  public static string? For(IReadOnlyList<Card> hand, Text.Words? words = null)
  {
    if (hand.Count == 0)
      return null;

    var trump = HandStrength.Best(hand, HandStrength.Tricks);
    var tricks = (int)Math.Round(HandStrength.Tricks(hand, trump), MidpointRounding.AwayFromZero);
    return $"≈ {tricks} trick{(tricks == 1 ? "" : "s")} if {CardText.Symbol(trump)} is trump";
  }
}
