using Hoss.Domain;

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
  /// <summary>The summary of the last hand, or null when no hand has been scored since the last deal.</summary>
  public static HandSummary? For(TableView view) => throw new NotImplementedException();

  /// <summary>"+5", "−4" (a real minus sign) or "±0".</summary>
  public static string Signed(int points) => throw new NotImplementedException();
}
