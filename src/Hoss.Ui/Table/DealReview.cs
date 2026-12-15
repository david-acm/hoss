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
  public static DealReview? For(TableView view) => throw new NotImplementedException();
}
