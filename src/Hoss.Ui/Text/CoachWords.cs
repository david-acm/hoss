using Hoss.Domain;

namespace Hoss.Ui.Text;

/// <summary>
/// LEARN TO PLAY's coach (<see cref="Table.Coach"/>, Components/Coach): each step's title, its words worded from what
/// happened, the notes, the buttons and the trump ladder. Names, cards and suit symbols arrive filled in.
/// </summary>
public sealed record CoachWords
{
  public required string Skip { get; init; }
  public required string GotIt { get; init; }
  public required string Next { get; init; }
  public required string PlayOn { get; init; }
  public required string Lesson { get; init; }

  // The seating intro.

  public required string SeatsTitle { get; init; }

  /// <summary>(partner, left, right): "Cy sits across from you: your partner. Ben and Dee are the other team."</summary>
  public required Func<string, string, string, string> Seats { get; init; }

  public required string YouDealFirst { get; init; }
  public required string YourPartner { get; init; }
  public required string Them { get; init; }

  // Dealing and bidding.

  public required string DealTitle { get; init; }
  public required string Deal { get; init; }
  public required string BiddingTitle { get; init; }
  public required string Bidding { get; init; }
  public required string BiddingNote { get; init; }

  public required string YourBidTitle { get; init; }

  // The bid: each line words one of the server's advice reasons (Features/GetGame/AdviceReason). "About N tricks" is the
  // server's estimate of what your team takes with that trump (the Hard bot's guesses over your own cards).

  /// <summary>Without advice: "Bid how many of the 6 tricks your team will take, or pass."</summary>
  public required string YourBidPlain { get; init; }

  /// <summary>(the least bid): "Everyone passed, so you must bid. Bid 1: the least allowed."</summary>
  public required Func<string, string> MustBid { get; init; }

  /// <summary>(the bid): "Everyone passed, so you must bid. Bid 3."</summary>
  public required Func<string, string> MustBidThis { get; init; }

  /// <summary>(who went Hoss): "Ben went Hoss: pass, and try to take one trick."</summary>
  public required Func<string, string> PassOnHoss { get; init; }

  /// <summary>(partner): "Cy has the high bid: pass and let your team play it."</summary>
  public required Func<string, string> PartnerHasTheBid { get; init; }

  /// <summary>(tricks, the high bid): "Your team should take about 2 tricks: not enough to beat 3. Pass."</summary>
  public required Func<int, string, string> NotEnough { get; init; }

  /// <summary>(tricks): "Your team should take about 1 trick: too few to bid. Pass."</summary>
  public required Func<int, string> TooFew { get; init; }

  /// <summary>(tricks, trump symbol, bid): "Your team should take about 3 tricks with ♠ as trump: bid 3, the least that wins."</summary>
  public required Func<int, string, string, string> DealerBids { get; init; }

  /// <summary>(tricks, trump symbol, bid): "Your team should take about 3 tricks with ♠ as trump: bid 3."</summary>
  public required Func<int, string, string, string> Bid { get; init; }

  /// <summary>(trump symbol): "Your cards can take all 6 alone with ♠ as trump: go Hoss."</summary>
  public required Func<string, string> GoHoss { get; init; }

  /// <summary>"Your cards can take all 6 alone: go Double Hoss."</summary>
  public required string GoDoubleHoss { get; init; }

  public required string HossNote { get; init; }

  // Going Hoss and naming trump.

  public required string HossTitle { get; init; }
  public required string YouWentHoss { get; init; }

  /// <summary>(who): "Ben went Hoss: alone, partner sitting out, needing all 6 tricks."</summary>
  public required Func<string, string> WentHoss { get; init; }

  /// <summary>(points): "+12 for all 6, −12 at the first trick lost."</summary>
  public required Func<int, string> HossPoints { get; init; }

  public required string NamingTrumpTitle { get; init; }

  /// <summary>(the bid winner): "Ben won the bid, so Ben names trump."</summary>
  public required Func<string, string> NamesTrump { get; init; }

  public required string NameTrumpTitle { get; init; }

  /// <summary>(the strongest suit's name): "You won the bid, so you name trump. Spades is your strongest."</summary>
  public required Func<string, string> NameTrump { get; init; }

  /// <summary>(the suit's name): "You went Hoss, so you name trump. Spades gives you the best chance at all 6."</summary>
  public required Func<string, string> NameTrumpForHoss { get; init; }

  /// <summary>Without advice: "You won the bid, so you name trump."</summary>
  public required string NameTrumpPlain { get; init; }

  public required string NameTrumpNote { get; init; }

  // The trump ladder.

  /// <summary>(the suit's name in capitals, its symbol): "TRUMP IS SPADES ♠".</summary>
  public required Func<string, string, string> TrumpIs { get; init; }

  public required string Ladder { get; init; }
  public required string OtherSuitsTitle { get; init; }

  /// <summary>(the suit of the same colour): "Other suits run A down to 9. Clubs lost its jack: it's trump now."</summary>
  public required Func<string, string> OtherSuits { get; init; }

  public required string OtherSuitsNote { get; init; }
  public required string High { get; init; }
  public required string Low { get; init; }
  public required string RightBar { get; init; }
  public required string LeftBar { get; init; }

  /// <summary>The ladder read out (the trump suit's name, lower case).</summary>
  public required Func<string, string> TrumpLadderLabel { get; init; }

  /// <summary>The other suits read out (the suit without its jack, lower case).</summary>
  public required Func<string, string> OtherSuitsLabel { get; init; }
  /// <summary>One plain suit in a row (the first game), read out.</summary>
  public required string RanksLabel { get; init; }

  // The play.

  public required string LeadTitle { get; init; }

  /// <summary>Without advice: "You lead: any card you hold."</summary>
  public required string LeadPlain { get; init; }

  /// <summary>(card): "You lead 9♥: your only card."</summary>
  public required Func<string, string> LeadOnly { get; init; }

  /// <summary>(card): "You lead. Your team bid: lead J♠ to draw their trumps."</summary>
  public required Func<string, string> LeadTrump { get; init; }

  /// <summary>(card): "You lead. Lead 9♠, a trump."</summary>
  public required Func<string, string> LeadATrump { get; init; }

  /// <summary>(card): "You lead. Try K♦: nothing anyone else holds in its suit beats it."</summary>
  public required Func<string, string> LeadBoss { get; init; }

  /// <summary>(card): "You lead. Nothing sure to win: lead 9♥."</summary>
  public required Func<string, string> LeadLowest { get; init; }

  public required string FollowTitle { get; init; }

  /// <summary>(the symbol led): "♠ was led, so play a ♠."</summary>
  public required Func<string, string> MustFollow { get; init; }

  /// <summary>(the symbol led): "No ♠? Play anything."</summary>
  public required Func<string, string> CantFollow { get; init; }

  /// <summary>(card): "9♠ is your only card."</summary>
  public required Func<string, string> FollowOnly { get; init; }

  /// <summary>(partner, card): "Cy is winning: play 9♠."</summary>
  public required Func<string, string, string> PartnerWinning { get; init; }

  /// <summary>(partner, next opponent, card): "Cy is winning, but Ben plays after you: take it with K♦ to keep it."</summary>
  public required Func<string, string, string, string> OvertakePartner { get; init; }

  /// <summary>(card): "K♠ can take it."</summary>
  public required Func<string, string> CanTake { get; init; }

  /// <summary>(card): "Trump it with 9♦."</summary>
  public required Func<string, string> TrumpIt { get; init; }

  /// <summary>(card): "You can't take it: play 9♠."</summary>
  public required Func<string, string> CantTake { get; init; }

  // The score.

  public required string ScoringTitle { get; init; }

  /// <summary>(ours, bid, tricks, points): "Your team bid 3 and took 4: +4. Only the bidders score."</summary>
  public required Func<bool, string, int, string, string> Scoring { get; init; }

  public required string ScoringNote { get; init; }
}
