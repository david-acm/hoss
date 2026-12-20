namespace Hoss.Domain.Bots;

/// <summary>What a seat has to decide now; one per kind of move.</summary>
public enum BotDecision
{
  Deal,
  Bid,
  NameTrump,
  AskPartner,
  GiveCard,
  Play,
}
