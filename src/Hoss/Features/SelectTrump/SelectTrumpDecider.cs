using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.SelectTrump;

public static class SelectTrumpDecider
{
  /// <summary>
  /// Only the bid winner, only once bidding is won: any suit (rule 6). Play then opens with the player
  /// after the dealer, whoever won the bid (rule 11) — except after a Hoss or Double Hoss, where the lone
  /// player answers the partner exchange first (rules 5, 7, 8; see <c>AskPartnerCard</c>).
  /// </summary>
  public static IReadOnlyList<object> Decide(SelectTrump command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (Seating.Refuse(player) is { } waiting)
      return [waiting];

    if (state.Stage != GameStage.SelectingTrump)
      return [new WrongStage(GameStage.SelectingTrump, state.Stage)];

    var winner = state.WinningBid!.Seat;
    if (player.Seat != winner)
      return [new NotYourTurn(command.PlayerId, winner)];

    if (!Enum.IsDefined(command.Trump))
      return [new UnknownSuit(command.Trump)];

    return [new V1.TrumpSelected(command.PlayerId, command.Trump)];
  }
}
