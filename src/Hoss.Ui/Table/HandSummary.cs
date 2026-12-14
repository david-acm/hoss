using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>
/// The last scored hand as the viewer reads it: made or set, theirs or ours, first ("WE MADE IT!" +5), then
/// one short line ("You bid 4 · took 5"), then the game score with this hand's change per team.
/// Built from <see cref="Features.GetGame.GameResponse.LastHand"/>; no rules of its own beyond reading the
/// sign of the points the server scored.
/// </summary>
public sealed record HandSummary(
  int HandNumber, bool Ours, bool Made, string Headline, string Points, string Line,
  int ScoreUs, int ScoreThem, int ChangeUs, int ChangeThem)
{
  /// <summary>A Hoss or Double Hoss hand: the big swing gets the bigger pop.</summary>
  public bool Big { get; init; }

  /// <summary>The line with the hand's trump after the bid, as the summary shows it: "Cy bid 2 ♦ · took 6", "Your Hoss ♠ · took all 6".</summary>
  public string TrumpLine { get; init; } = "";

  /// <summary>The summary of the last hand, or null when no hand has been scored since the last deal.</summary>
  public static HandSummary? For(TableView view)
  {
    if (view.Game.LastHand is not { } hand)
      return null;

    var ours = hand.BiddingTeam == view.Us;
    var made = hand.Points > 0;
    var headline = (ours, made) switch
    {
      (true, true) => "WE MADE IT!",
      (true, false) => "SET!",
      (false, true) => "THEY MADE IT",
      (false, false) => "THEY'RE SET!",
    };
    var change = (Us: ours ? hand.Points : 0, Them: ours ? 0 : hand.Points);
    return new(hand.HandNumber, ours, made, headline, Signed(hand.Points), LineFor(view, hand, withTrump: false),
      view.ScoreUs, view.ScoreThem, change.Us, change.Them)
    { Big = hand.WinningBid.Bid is Bid.Hoss or Bid.DoubleHoss, TrumpLine = LineFor(view, hand, withTrump: true) };
  }

  /// <summary>"+5", "−4" (a real minus sign) or "±0".</summary>
  public static string Signed(int points) => points switch
  {
    > 0 => $"+{points}",
    < 0 => $"\u2212{-points}",
    _ => "\u00B10",
  };

  /// <summary>
  /// "You bid 4 · took 5", "Cy bid 3 · took 1 of 4", "Your Hoss · took all 6", "Ben's Hoss · took 1 of 2" (a hand
  /// stops as soon as the bidders are set, so a set that ends early counts only the tricks played).
  /// </summary>
  private static string LineFor(TableView view, HandResultView hand, bool withTrump)
  {
    var trump = withTrump ? $" {CardText.Symbol(hand.Trump)}" : "";
    var bidder = hand.WinningBid.Seat;
    var taken = hand.BiddingTeam == Team.NorthSouth ? hand.Tricks.NorthSouth : hand.Tricks.EastWest;
    var played = hand.Tricks.NorthSouth + hand.Tricks.EastWest;
    if (hand.WinningBid.Bid is not (Bid.Hoss or Bid.DoubleHoss))
      return $"{view.NameOf(bidder)} bid {(int)hand.WinningBid.Bid}{trump} · took {taken}" + (played < TableView.TricksPerHand ? $" of {played}" : "");

    var whose = view.Seated && bidder == view.MySeat ? "Your" : $"{view.NameOf(bidder)}'s";
    var took = taken == TableView.TricksPerHand ? $"all {TableView.TricksPerHand}" : $"{taken} of {played}";
    return $"{whose} {TableView.BidText(hand.WinningBid.Bid)}{trump} · took {took}";
  }
}
