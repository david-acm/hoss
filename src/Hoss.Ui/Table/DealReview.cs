using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>
/// SEE THE HANDS: the last scored hand as it was dealt, as the viewer reads it. One row per seat (the viewer, their
/// partner, then the opponents), each with its six cards in the hand's trump order and its tags (DEALER, the winning
/// bid, SAT OUT), and one line for the Hoss swap. Built from <see cref="GameResponse.LastDeal"/>; no rules of its own.
/// </summary>
public sealed record DealReview(int HandNumber, IReadOnlyList<DealReview.Row> Rows, string? SwapLine)
{
  public sealed record Row(int Seat, string Name, bool Us, IReadOnlyList<string> Tags, IReadOnlyList<Card> Cards);

  /// <summary>The review of the last scored hand, or null when the game has none to show.</summary>
  public static DealReview? For(TableView view)
  {
    if (view.Game.LastDeal is not { } deal)
      return null;

    // The result of the same hand, for its trump and its winning bid (the server keeps both until the next deal).
    var hand = view.Game.LastHand is { } last && last.HandNumber == deal.HandNumber ? last : null;
    var me = view.MySeat;
    int[] order = [me, (me + 2) % Seat.Count, (me + 1) % Seat.Count, (me + 3) % Seat.Count];
    var rows = order
      .Select(seat => deal.Hands.FirstOrDefault(h => h.Seat == seat))
      .OfType<SeatCardsView>()
      .Select(h => new Row(h.Seat, view.NameOf(h.Seat), view.IsUs(h.Seat), TagsOf(h.Seat, deal, hand), HandOrder.Sort(h.Cards, hand?.Trump)))
      .ToList();
    return new DealReview(deal.HandNumber, rows, deal.Swap is { } swap ? SwapLineOf(view, swap) : null);
  }

  private static IReadOnlyList<string> TagsOf(int seat, DealView deal, HandResultView? hand)
  {
    var tags = new List<string>();
    if (seat == deal.Dealer)
      tags.Add("DEALER");
    if (hand?.WinningBid is { } bid && bid.Seat == seat)
      tags.Add(bid.Bid is Bid.Hoss or Bid.DoubleHoss ? TableView.BidText(bid.Bid).ToUpperInvariant() : $"BID {TableView.BidText(bid.Bid)}");
    if (deal.Swap?.Partner == seat)
      tags.Add("SAT OUT");
    return tags;
  }

  /// <summary>"Ana asked Cy for the best ♦ · got K♦", "You played alone, no swap". Never the discard.</summary>
  private static string SwapLineOf(TableView view, SwapView swap)
  {
    var lone = view.NameOf(swap.LoneSeat);
    if (swap.Ask.Request == PartnerCardRequest.Skip)
      return $"{lone} played alone, no swap";

    var partner = view.Seated && swap.Partner == view.MySeat ? "you" : view.NameOf(swap.Partner);
    var what = swap.Ask is { Request: PartnerCardRequest.BestOf, Suit: { } suit } ? $"the best {CardText.Symbol(suit)}" : "the best card";
    var got = swap.Given is { } card ? $" · got {CardText.Short(card)}" : "";
    return $"{lone} asked {partner} for {what}{got}";
  }
}
