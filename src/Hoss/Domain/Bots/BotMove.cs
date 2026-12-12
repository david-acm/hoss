namespace Hoss.Domain.Bots;

/// <summary>
/// A bot's move: a closed set, one record per <see cref="BotDecision"/>. The driver plays each through the
/// same decider a human's request runs, so a bot obeys exactly the same rules.
/// </summary>
public abstract record BotMove
{
  private BotMove()
  {
  }

  /// <summary>The dealer deals (the shuffle happens at the edge, as for a human).</summary>
  public sealed record Deal : BotMove;

  public sealed record Bid(Domain.Bid Value) : BotMove;

  public sealed record NameTrump(Suit Trump) : BotMove;

  /// <summary>The lone player's exchange in one move: skip, or ask and discard (rules 7, 8).</summary>
  public sealed record AskPartner(PartnerCardRequest Request, Suit? Suit, Card? Discard) : BotMove;

  /// <summary>The partner who sits out gives the lone player a card.</summary>
  public sealed record GiveCard(Card Card) : BotMove;

  public sealed record Play(Card Card) : BotMove;
}
