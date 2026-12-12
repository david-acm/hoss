using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.GivePartnerCard;

public static class GivePartnerCardDecider
{
  /// <summary>
  /// After the lone player asks (and discards), the partner who sits out gives one card it holds (rule 8),
  /// which brings the lone player back to six and opens play. Asked for
  /// "your best &lt;suit&gt;", it must be the highest card of that effective suit with the named trump (the
  /// left bar counts as trump); holding none of it, or asked for "your best card", it is the partner's choice.
  /// </summary>
  public static IReadOnlyList<object> Decide(GivePartnerCard command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (state.Stage != GameStage.Exchanging)
      return [new WrongStage(GameStage.Exchanging, state.Stage)];

    if (player.Seat != state.SittingOut || state.CurrentSeat != state.SittingOut)
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    var hand = state.Hands[player.Seat];
    if (!hand.Contains(command.Card))
      return [new CardNotInHand(command.PlayerId, command.Card)];

    var ask = state.PartnerAsk!;
    var allowed = PartnerCard.Allowed(hand, state.Trump!.Value, ask.Request == PartnerCardRequest.BestOf ? ask.Suit : null);
    if (!allowed.Contains(command.Card))
      return [new MustGiveBest(command.PlayerId, command.Card, allowed[0])];

    return [new V1.PartnerCardGiven(command.PlayerId, command.Card)];
  }
}
