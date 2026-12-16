using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>
/// The coach's words for the server's advice (docs/decisions/0010-server-sends-results.md): the server sends what to do
/// and why as an <see cref="AdviceReason"/>, never a sentence, and these are the lines for each reason. One place, so the
/// lines can move into the app's Words with the table when it gets its Spanish. Pure.
/// </summary>
public static class AdviceWords
{
  /// <summary>YOUR BID's line for a bid's advice.</summary>
  public static string Bid(Advice advice, TableView view)
  {
    var bid = advice.Bid ?? Domain.Bid.Pass;
    var about = advice.Tricks ?? 0;
    var trump = advice.Trump is { } suit ? CardText.Symbol(suit) : "";
    var number = TableView.BidText(bid);
    var least = view.LegalBids.FirstOrDefault(b => b is >= Domain.Bid.One and <= Domain.Bid.Six);
    return advice.Reason switch
    {
      AdviceReason.MustBid when bid == least => $"Everyone passed, so you must bid. Bid {number}: the least allowed.",
      AdviceReason.MustBid => $"Everyone passed, so you must bid. Bid {number}.",
      AdviceReason.TheyWentHoss => $"{(view.HighBid is { } hoss ? view.NameOf(hoss.Seat) : "They")} went Hoss: pass, and try to take one trick.",
      AdviceReason.PartnerHasTheBid => $"{view.NameOf(view.SeatAt(SeatPosition.Top))} has the high bid: pass and let your team play it.",
      AdviceReason.TooWeak when view.HighBid is { } high => $"Your hand takes about {about}: not enough to beat {TableView.BidText(high.Bid)}. Pass.",
      AdviceReason.TooWeak => $"Your hand takes about {about}: too few to bid. Pass.",
      AdviceReason.LeastThatWins => $"Your hand takes about {about} with {trump} as trump: bid {number}, the least that wins.",
      AdviceReason.GoHoss => $"Your hand can take all 6 alone with {trump} as trump: go Hoss.",
      AdviceReason.GoDoubleHoss => "Your hand can take all 6 alone: go Double Hoss.",
      _ => $"Your hand takes about {about} with {trump} as trump: bid {number}.",
    };
  }

  /// <summary>NAME TRUMP's line for a trump's advice.</summary>
  public static string Trump(Advice advice) => advice.Reason switch
  {
    AdviceReason.BestForHoss => $"You went Hoss, so you name trump. {advice.Trump} gives you the best chance at all 6.",
    _ => $"You won the bid, so you name trump. {advice.Trump} is your strongest.",
  };

  /// <summary>YOUR LEAD's line for a lead's advice.</summary>
  public static string Lead(Advice advice)
  {
    var card = advice.Card is { } c ? CardText.Short(c) : "";
    return advice.Reason switch
    {
      AdviceReason.OnlyCard => $"You lead {card}: your only card.",
      AdviceReason.DrawTrumps => $"You lead. Your team bid: lead {card} to draw their trumps.",
      AdviceReason.LeadTrump => $"You lead. Lead {card}, a trump.",
      AdviceReason.LeadBoss => $"You lead. Try {card}: nothing left in its suit beats it.",
      _ => $"You lead. Nothing sure to win: lead {card}.",
    };
  }

  /// <summary>FOLLOW SUIT's advice, after the line that says what must be followed.</summary>
  public static string Follow(Advice advice, TableView view)
  {
    var card = advice.Card is { } c ? CardText.Short(c) : "";
    return advice.Reason switch
    {
      AdviceReason.OnlyCard => $"{card} is your only card.",
      AdviceReason.PartnerWinning => $"{view.NameOf(view.SeatAt(SeatPosition.Top))} is winning: play {card}.",
      AdviceReason.TakeIt => $"{card} can take it.",
      AdviceReason.TrumpIt => $"Trump it with {card}.",
      _ => $"You can't take it: play {card}.",
    };
  }
}
