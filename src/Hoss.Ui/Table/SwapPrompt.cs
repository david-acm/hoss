using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>
/// The Hoss swap as one viewer sees it (rule 8): what the lone player asks for by default, the card that best answers the
/// ask, and the panel's words. Whose move the swap is stays with the table (<see cref="TableView.IsAskingPartner"/>,
/// <see cref="TableView.IsGivingCard"/>), what the player chooses with <see cref="SwapChoice"/>.
/// </summary>
public sealed class SwapPrompt(TableView view)
{
  private GameResponse Game => view.Game;

  /// <summary>What the lone player asks their partner for unless they choose otherwise: the best trump.</summary>
  public PartnerAsk? DefaultAsk => Game.Trump is { } trump ? new PartnerAsk(PartnerCardRequest.BestOf, trump) : null;

  /// <summary>The partner's card that best answers the ask (pre-selected, only a suggestion): the strongest of the
  /// suit asked (its effective suit, so the left bar counts as trump), or the strongest card; null if none matches.</summary>
  public Card? SuggestedGift => Game.PartnerAsk is not { } ask || Game.Trump is not { } trump ? null : ask.Request switch
  {
    PartnerCardRequest.BestOf => view.Hand.Where(c => Trumps.EffectiveSuit(c, trump) == ask.Suit).MaxBy(c => Trumps.Strength(c, trump)),
    PartnerCardRequest.BestCard => view.Hand.MaxBy(c => Trumps.Strength(c, trump)),
    _ => null,
  };

  /// <summary>The tag on the suggested card: "BEST ♠" or "BEST CARD".</summary>
  public string? AskTag => Game.PartnerAsk switch
  {
    { Request: PartnerCardRequest.BestOf, Suit: { } suit } => view.W.BestTag(CardText.Symbol(suit)),
    { Request: PartnerCardRequest.BestCard } => view.W.BestCardTag,
    _ => null,
  };

  /// <summary>The partner who sits out: "Cy" (or "you").</summary>
  public string PartnerName => Game.SittingOut is { } seat ? view.NameOf(seat) : "";

  /// <summary>The heading for those waiting: "ANA PLAYS ALONE", "ANA PLAYS DOUBLE HOSS", "YOU PLAY ALONE".</summary>
  public string Title =>
    view.W.PlaysAlone(view.LoneName, Game.LoneSeat is { } lone && view.IsMe(lone), Game.WinningBid?.Bid == Bid.DoubleHoss);

  /// <summary>Where the swap stands: "Deciding on a swap with Cy", "Asked Cy for the best ♠".</summary>
  public string Line => Game.PartnerAsk switch
  {
    null => view.W.SwapDeciding(PartnerName, PartnerIsMe),
    { Request: PartnerCardRequest.BestOf, Suit: { } suit } => view.W.SwapAskedBest(PartnerName, PartnerIsMe, CardText.Symbol(suit)),
    _ => view.W.SwapAskedBestCard(PartnerName, PartnerIsMe),
  };

  private bool PartnerIsMe => Game.SittingOut is { } seat && view.IsMe(seat);
}
