namespace Hoss.Ui.Table;

/// <summary>The ideas the LEARN TO PLAY coach teaches, one at a time, in this order (stub).</summary>
public enum CoachTip
{
  Bidding,
  Hoss,
  Trump,
  Bars,
  Follow,
  Scoring,
}

/// <summary>One coach bubble: a short title and one or two sentences; the last one ends the lesson.</summary>
public sealed record CoachLine(CoachTip Tip, string Title, string Text, bool Last = false);

/// <summary>The LEARN TO PLAY coach (stub).</summary>
public static class Coach
{
  public static CoachLine? Next(TableView view, IReadOnlySet<CoachTip> seen) => throw new NotImplementedException();
}
