using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>One scored hand as the game-won table shows it, from the viewer's side.</summary>
/// <param name="Contract">"We bid 4, took 5", "Their Hoss, 6 of 6", "Our Hoss, took 1" (set: it stopped at the first lost trick).</param>
/// <param name="Bidder">The winning bidder's name (shown where it fits).</param>
/// <param name="Points">This hand's points for the bidders: "+5", "−4".</param>
/// <param name="Us">Our game score after the hand.</param>
public sealed record HistoryRow(int Hand, bool Ours, string Contract, string Bidder, string Points, bool Made, int Us, int Them);

/// <summary>The hands left out before the recent ones: "1–4" and "4 earlier hands".</summary>
public sealed record EarlierHands(string Hands, string Label);

/// <summary>
/// The game-won screen's hand-by-hand table: the most recent <see cref="Recent"/> hands, after one row
/// standing for the earlier ones, so a long game still fits the screen. The last row's totals are the final
/// score. Read straight from <see cref="GameResponse.History"/>; no rules of its own.
/// </summary>
public sealed record HistoryTable(EarlierHands? Earlier, IReadOnlyList<HistoryRow> Rows)
{
  public const int Recent = 6;

  public static HistoryTable For(TableView view)
  {
    var history = view.Game.History;
    var shown = history.TakeLast(Recent).ToList();
    var hidden = history.Count - shown.Count;
    var earlier = hidden switch
    {
      0 => null,
      1 => new EarlierHands($"{history[0].HandNumber}", "1 earlier hand"),
      _ => new EarlierHands($"{history[0].HandNumber}–{history[hidden - 1].HandNumber}", $"{hidden} earlier hands"),
    };
    return new(earlier, [.. shown.Select(hand => RowFor(view, hand))]);
  }

  private static HistoryRow RowFor(TableView view, HandHistoryView hand)
  {
    var ours = hand.BiddingTeam == view.Us;
    var points = hand.BiddingTeam == Team.NorthSouth ? hand.NorthSouthPoints : hand.EastWestPoints;
    var contract = hand.Bid is Bid.Hoss or Bid.DoubleHoss
      ? $"{(ours ? "Our" : "Their")} {TableView.BidText(hand.Bid)}, " +
        (hand.BidderTricks == TableView.TricksPerHand ? $"{hand.BidderTricks} of {TableView.TricksPerHand}" : $"took {hand.BidderTricks}")
      : $"{(ours ? "We" : "They")} bid {(int)hand.Bid}, took {hand.BidderTricks}";
    var (us, them) = view.Us == Team.NorthSouth
      ? (hand.Totals.NorthSouth, hand.Totals.EastWest)
      : (hand.Totals.EastWest, hand.Totals.NorthSouth);
    return new(hand.HandNumber, ours, contract, view.At(hand.Bidder)?.Name ?? "", HandSummary.Signed(points), points > 0, us, them);
  }
}
