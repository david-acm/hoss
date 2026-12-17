using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>
/// Guided mode's bid hint (owner decision 2, behind the <c>BidHint</c> flag): about how many tricks your side takes with
/// its best trump, as the server's advice estimates it (the Hard bot's guesses over your own cards,
/// docs/decisions/0010-server-sends-results.md). Worded as an estimate ("≈ 3 tricks if ♠ is trump"), never as a bid to make.
/// </summary>
public static class BidHint
{
  /// <summary>The hint for a bid's <paramref name="advice"/> in <paramref name="words"/>, or null without an estimate.</summary>
  public static string? For(Advice? advice, Text.Words? words = null) =>
    advice is { Bid: not null, Tricks: { } tricks, Trump: { } trump }
      ? (words ?? Text.Words.English).Table.BidHint(tricks, CardText.Symbol(trump))
      : null;
}
