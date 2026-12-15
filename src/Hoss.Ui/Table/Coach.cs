using Hoss.Domain;

namespace Hoss.Ui.Table;

/// <summary>The ideas the LEARN TO PLAY coach teaches, one at a time, in this order.</summary>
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

/// <summary>
/// The LEARN TO PLAY coach (owner decision 1, behind the <c>LearnMode</c> flag): the next idea worth saying at the
/// table's moment, among those not yet taught. The lesson is a real game with a random deal, so each line is worded
/// from what actually happened (the trump named, the suit led, the hand's score), and an idea whose moment passed
/// unseen is simply not taught. Pure: the rules come from <see cref="TableView"/> and <see cref="Trumps"/>.
/// </summary>
public static class Coach
{
  /// <summary>The first idea of <see cref="CoachTip"/> not in <paramref name="seen"/> that fits the table now, or null.</summary>
  public static CoachLine? Next(TableView view, IReadOnlySet<CoachTip> seen) =>
    Enum.GetValues<CoachTip>().Where(tip => !seen.Contains(tip)).Select(tip => Line(tip, view)).FirstOrDefault(line => line is not null);

  private static CoachLine? Line(CoachTip tip, TableView view) => tip switch
  {
    CoachTip.Bidding when view.Stage == GameStage.Bidding => new(tip, "BIDDING",
      "Everyone bids before trump is named: how many of the 6 tricks your team will take with the trump you'd pick. The highest bid names it."),
    CoachTip.Hoss when view.IsMyBid || view.Game.LoneSeat is not null => new(tip, "GOING HOSS",
      "HOSS is the big bid: you play alone while your partner sits out, and you must take all 6 tricks. +12 if you do, −12 if not."),
    CoachTip.Trump when view.Stage == GameStage.SelectingTrump => new(tip, "NAMING TRUMP", view.NamesTrump
      ? "You won the bid, so you pick trump. Choose the suit you hold most of, counting its jacks."
      : view.Game.WinningBid is { } won ? $"{view.NameOf(won.Seat)} won the bid, so {view.NameOf(won.Seat)} picks trump." : "The bid winner picks trump."),
    CoachTip.Bars when view.Stage is GameStage.Exchanging or GameStage.Playing && view.Trump is { } trump => new(tip, "THE BARS", Bars(trump)),
    CoachTip.Follow when view.IsMyTurn && view.Led is { } led => new(tip, "FOLLOW SUIT", Follow(view, led)),
    CoachTip.Scoring when view.Game.LastHand is { } last => new(tip, "SCORING", Scoring(view, last), Last: true),
    _ => null,
  };

  private static string Bars(Suit trump)
  {
    var left = Trumps.SameColour(trump);
    return $"{trump} is trump. The right bar, {Jack(trump)}, is the top card; the left bar, {Jack(left)}, is next and counts as a {One(trump)}. Then A K Q 10 9.";
  }

  private static string Follow(TableView view, Suit led)
  {
    var symbol = CardText.Symbol(led);
    if (view.MustFollow)
      return $"{symbol} was led, so you must play a {symbol}: that's following suit.";
    return led == view.Trump
      ? "You have no trump, so you may play any card; it can't take this trick."
      : $"You have no {symbol}, so you may play any card. A trump takes the trick; anything else is thrown away.";
  }

  private static string Scoring(TableView view, Features.GetGame.HandResultView last)
  {
    var ours = last.BiddingTeam == view.Us;
    var tricks = last.BiddingTeam == Team.NorthSouth ? last.Tricks.NorthSouth : last.Tricks.EastWest;
    var points = last.Points >= 0 ? $"+{last.Points}" : $"−{-last.Points}";
    return $"{(ours ? "Your" : "Their")} team bid {TableView.BidText(last.WinningBid.Bid)} and took {tricks} trick{(tricks == 1 ? "" : "s")}: {points}. "
      + "Only the bidding team scores: its tricks if it makes the bid, minus the bid if not. First to 31 wins.";
  }

  private static string Jack(Suit suit) => CardText.Short(new Card(Rank.Jack, suit));

  /// <summary>"heart" for Hearts.</summary>
  private static string One(Suit suit) => suit.ToString().TrimEnd('s').ToLowerInvariant();
}
