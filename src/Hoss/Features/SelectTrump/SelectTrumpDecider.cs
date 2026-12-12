using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.SelectTrump;

public static class SelectTrumpDecider
{
  /// <summary>
  /// Only the bid winner, only once bidding is won: any suit (rule 6). Play then opens with the player
  /// after the dealer, whoever won the bid (rule 11).
  /// </summary>
  // Extension point for Hoss / Double Hoss: the partner exchange (rules 7, 8) comes after trump is named.
  public static IReadOnlyList<object> Decide(SelectTrump command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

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
