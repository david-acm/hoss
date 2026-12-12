using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.AskPartnerCard;

public static class AskPartnerCardDecider
{
  /// <summary>
  /// Once trump is named after a Hoss or Double Hoss, the lone player answers the exchange once: skip, ask
  /// for "your best card", or ask for "your best &lt;suit&gt;" (rules 5, 7, 8).
  /// </summary>
  public static IReadOnlyList<object> Decide(AskPartnerCard command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (state.Stage != GameStage.Exchanging)
      return [new WrongStage(GameStage.Exchanging, state.Stage)];

    if (player.Seat != state.LoneSeat)
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    if (state.PartnerAsk is not null)
      return [new PartnerCardAlreadyAsked(command.PlayerId)];

    if (!IsValid(command.Request, command.Suit))
      return [new InvalidPartnerRequest(command.Request, command.Suit)];

    return [new V1.PartnerCardAsked(command.PlayerId, command.Request, command.Suit)];
  }

  /// <summary>A suit goes with BestOf, and only with BestOf.</summary>
  private static bool IsValid(PartnerCardRequest request, Suit? suit) => request switch
  {
    PartnerCardRequest.BestOf => suit is { } s && Enum.IsDefined(s),
    PartnerCardRequest.Skip or PartnerCardRequest.BestCard => suit is null,
    _ => false,
  };
}
