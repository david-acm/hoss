using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.Discard;

public static class DiscardDecider
{
  /// <summary>
  /// Having received the partner's card, the lone player discards any card they hold, the received one
  /// included, back to six (rule 7). Play then opens with the player after the dealer (rule 11).
  /// </summary>
  public static IReadOnlyList<object> Decide(Discard command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (state.Stage != GameStage.Exchanging)
      return [new WrongStage(GameStage.Exchanging, state.Stage)];

    if (player.Seat != state.LoneSeat || state.CurrentSeat != state.LoneSeat)
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    if (state.ReceivedCard is null)
      return [new NoCardToDiscard(command.PlayerId)];

    if (!state.Hands[player.Seat].Contains(command.Card))
      return [new CardNotInHand(command.PlayerId, command.Card)];

    return [new V1.CardDiscarded(command.PlayerId, command.Card)];
  }
}
