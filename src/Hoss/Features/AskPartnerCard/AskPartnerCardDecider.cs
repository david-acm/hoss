using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.AskPartnerCard;

public static class AskPartnerCardDecider
{
  /// <summary>
  /// Once trump is named after a Hoss or Double Hoss, the lone player answers the exchange once: skip, or
  /// ask for "your best card" or "your best &lt;suit&gt;" and, in the same move, get rid of one card they hold
  /// (rules 5, 7, 8). The partner's card then brings them back to six.
  /// </summary>
  public static IReadOnlyList<object> Decide(AskPartnerCard command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (Seating.Refuse(player) is { } waiting)
      return [waiting];

    if (state.Stage != GameStage.Exchanging)
      return [new WrongStage(GameStage.Exchanging, state.Stage)];

    if (player.Seat != state.LoneSeat)
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    if (state.PartnerAsk is not null)
      return [new PartnerCardAlreadyAsked(command.PlayerId)];

    if (!IsValid(command.Request, command.Suit))
      return [new InvalidPartnerRequest(command.Request, command.Suit)];

    var asked = new V1.PartnerCardAsked(command.PlayerId, command.Request, command.Suit);
    if (command.Request == PartnerCardRequest.Skip)
      return command.Discard is null ? [asked] : [new NoDiscardOnSkip(command.PlayerId)];

    if (command.Discard is not { } discard)
      return [new DiscardRequired(command.PlayerId)];

    if (!state.Hands[player.Seat].Contains(discard))
      return [new CardNotInHand(command.PlayerId, discard)];

    return [asked, new V1.CardDiscarded(command.PlayerId, discard)];
  }

  /// <summary>A suit goes with BestOf, and only with BestOf.</summary>
  private static bool IsValid(PartnerCardRequest request, Suit? suit) => request switch
  {
    PartnerCardRequest.BestOf => suit is { } s && Enum.IsDefined(s),
    PartnerCardRequest.Skip or PartnerCardRequest.BestCard => suit is null,
    _ => false,
  };
}
