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

  /// <summary>
  /// The hint beside a lit bid (the first hands after the first game): the estimate, or the reason where the estimate would
  /// argue against the bid that is lit (a pass with good cards, or fewer than they come to).
  /// </summary>
  public static string? Beside(TableView view) => view.Advice switch
  {
    { Reason: AdviceReason.PartnerHasTheBid } => view.W.PartnerHasTheBid(view.NameOf(view.SeatAt(SeatPosition.Top))),
    { Reason: AdviceReason.TheyWentHoss } when view.HighBid is { } hoss => view.W.TheyWentHoss(view.NameOf(hoss.Seat)),
    { Reason: AdviceReason.LeastThatWins, Bid: { } bid, Tricks: { } tricks } when tricks > (int)bid => view.W.EnoughToWinTheBid(view.W.Bid(bid)),
    var advice => For(advice, view.Words),
  };
}
