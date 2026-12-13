using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.GivePartnerCard;

public static class GivePartnerCardDecider
{
  /// <summary>
  /// After the lone player asks (and discards), the partner who sits out gives one card it holds (rule 8),
  /// which brings the lone player back to six and opens play. The ask ("your best &lt;suit&gt;" or "your best
  /// card") is only a request: the partner chooses any card in their hand.
  /// </summary>
  public static IReadOnlyList<object> Decide(GivePartnerCard command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (Seating.Refuse(player) is { } waiting)
      return [waiting];

    if (state.Stage != GameStage.Exchanging)
      return [new WrongStage(GameStage.Exchanging, state.Stage)];

    if (player.Seat != state.SittingOut || state.CurrentSeat != state.SittingOut)
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    var hand = state.Hands[player.Seat];
    if (!hand.Contains(command.Card))
      return [new CardNotInHand(command.PlayerId, command.Card)];

    return [new V1.PartnerCardGiven(command.PlayerId, command.Card)];
  }
}
