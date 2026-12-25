using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlaceBid;

public static class PlaceBidDecider
{
  /// <summary>
  /// Once round the table, starting left of the dealer; the dealer bids last (rule 10). A bid is Pass or
  /// strictly higher than every earlier bid. If the first three pass, the dealer must bid (rule 4). After
  /// the dealer's bid the highest bidder wins the bidding. A Hoss stops the round: only the caller's two
  /// opponents still answer it, each once and even if they have already bid, with Pass or the Double Hoss
  /// overcall (rules 5, 6); <see cref="BidOrder"/> says whose turn that makes it, or that bidding is over.
  /// A Hoss or Double Hoss winner goes alone and their partner sits out (<see cref="V1.PlayingAlone"/>).
  /// </summary>
  public static IReadOnlyList<object> Decide(PlaceBid command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (Seating.Refuse(player) is { } waiting)
      return [waiting];

    if (state.Stage != GameStage.Bidding)
      return [new WrongStage(GameStage.Bidding, state.Stage)];

    if (player.Seat != state.CurrentSeat)
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    var isDealer = player.Seat == state.Dealer;
    if (BidRules.Reject(command.PlayerId, command.Bid, isDealer, state.Bids.Select(b => b.Bid)) is { } refused)
      return [refused];

    var placed = new V1.BidPlaced(command.PlayerId, command.Bid);
    var bids = state.Apply(placed).Bids;
    if (BidOrder.Next(state.Dealer!.Value, bids) is not null)
      return [placed];

    // Bids strictly increase, so the highest is unique; the stuck dealer guarantees it is not a Pass.
    var winner = bids.MaxBy(b => b.Bid)!;
    var won = new V1.BiddingWon(winner.PlayerId, winner.Bid);
    if (winner.Bid is not (Bid.Hoss or Bid.DoubleHoss))
      return [placed, won];

    return [placed, won, new V1.PlayingAlone(winner.PlayerId, ActiveSeats.ForLonePlayer(winner.Seat).SittingOut!.Value)];
  }
}
