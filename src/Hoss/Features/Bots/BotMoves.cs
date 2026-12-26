using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.DealHand;
using Hoss.Features.GivePartnerCard;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.SelectTrump;

namespace Hoss.Features.Bots;

/// <summary>
/// Plays a <see cref="BotMove"/> through the decider of the slice a human's request would run. The one
/// place a feature calls other slices (docs/decisions/0003-bots.md): bots obey exactly the human rules.
/// </summary>
public static class BotMoves
{
  public static IReadOnlyList<object> Run(BotMove move, PlayerId player, HossGame game, Shuffler shuffler, int? hossAnswerSeconds = null) => move switch
  {
    BotMove.Deal => DealHandDecider.Decide(new DealHand.DealHand(player), shuffler.Shuffle(Deck.All), game),
    BotMove.Bid bid => PlaceBidDecider.Decide(new PlaceBid.PlaceBid(player, bid.Value), game, hossAnswerSeconds),
    BotMove.NameTrump trump => SelectTrumpDecider.Decide(new SelectTrump.SelectTrump(player, trump.Trump), game),
    BotMove.AskPartner ask => AskPartnerCardDecider.Decide(new AskPartnerCard.AskPartnerCard(player, ask.Request, ask.Suit, ask.Discard), game),
    BotMove.GiveCard give => GivePartnerCardDecider.Decide(new GivePartnerCard.GivePartnerCard(player, give.Card), game),
    BotMove.Play play => PlayCardDecider.Decide(new PlayCard.PlayCard(player, play.Card), game),
    _ => throw new ArgumentOutOfRangeException(nameof(move), move, "Unknown bot move."),
  };
}
