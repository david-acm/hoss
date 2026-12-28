using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui.Table;

/// <summary>What the lone player sends: the ask, and the card given up for it (none for a skip).</summary>
public sealed record SwapAsk(PartnerAsk Ask, Card? GivenUp);

/// <summary>
/// The Hoss swap as this player is making it (rule 8). The lone player chooses what to ask their partner for and the card
/// to give up; the partner chooses the card to give. The choices stay on this screen until the page sends them.
/// </summary>
public sealed class SwapChoice
{
  private Card? _card;

  /// <summary>The ask the lone player chose, or null while it is the default one, the best trump (<see cref="SwapPrompt.DefaultAsk"/>).</summary>
  public PartnerAsk? ChosenAsk { get; private set; }

  private bool Skips => ChosenAsk is { Request: PartnerCardRequest.Skip };

  public void ChooseAsk(PartnerAsk? ask) => ChosenAsk = ask;

  public void ChooseCard(Card? card) => _card = card;

  /// <summary>The hand takes taps: the lone player gives up a card, unless they skip the swap, or the partner gives one.</summary>
  public bool TakesCards(TableView view) => (view.IsAskingPartner && !Skips) || view.IsGivingCard;

  /// <summary>The card chosen: for the partner, the suggested best match until they tap another.</summary>
  public Card? CardIn(TableView view) =>
    view.IsAskingPartner && Skips ? null
    : _card is { } card && view.Hand.Contains(card) ? card
    : view.IsGivingCard ? view.Swap.SuggestedGift
    : null;

  /// <summary>The tag on a card in the hand: the one given up, or the best match for what the partner is asked.</summary>
  public string? TagOf(TableView view, Card card) =>
    view.IsAskingPartner ? (card == CardIn(view) ? view.W.GiveUpTag : null)
    : view.IsGivingCard && card == view.Swap.SuggestedGift ? view.Swap.AskTag
    : null;

  /// <summary>The banner once the lone player skips the swap, when there is no card left to pick; null otherwise.</summary>
  public string? StatusOf(TableView view) => view.IsAskingPartner && Skips ? view.W.NoSwapStatus : null;

  /// <summary>The lone player's button: "ASK FOR BEST ♠ &amp; GIVE UP 9♦".</summary>
  public string AskLabel(TableView view) => AskOf(view) switch
  {
    { Request: PartnerCardRequest.Skip } => view.W.NoSwapButton,
    { } ask => view.W.AskAndGiveUp(ask.Suit is { } suit ? view.W.BestTag(CardText.Symbol(suit)) : view.W.BestCardTag,
      CardIn(view) is { } card ? CardText.Short(card) : view.W.ACard),
    _ => view.W.Swap,
  };

  /// <summary>The partner's button: "GIVE A♠ TO ANA".</summary>
  public string GiveLabel(TableView view) =>
    CardIn(view) is { } gift ? view.W.Give(CardText.Short(gift), view.LoneName) : view.W.GiveACardTo(view.LoneName);

  /// <summary>The swap to send, or null until the lone player has picked the card to give up (a skip needs none).</summary>
  public SwapAsk? ToSend(TableView view) =>
    AskOf(view) is not { } ask ? null
    : Skips ? new(ask, null)
    : CardIn(view) is { } card ? new(ask, card)
    : null;

  /// <summary>The server took the ask: the choices are made.</summary>
  public void Asked() => (ChosenAsk, _card) = (null, null);

  /// <summary>The server took the partner's card.</summary>
  public void Given() => _card = null;

  private PartnerAsk? AskOf(TableView view) => ChosenAsk ?? view.Swap.DefaultAsk;
}
