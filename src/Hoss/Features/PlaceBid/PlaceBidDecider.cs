using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlaceBid;

public static class PlaceBidDecider
{
  /// <summary>
  /// Once round the table, starting left of the dealer; the dealer bids last (rule 10). A bid is Pass or
  /// strictly higher than every earlier bid. If the first three pass, the dealer must bid (rule 4). After
  /// the fourth bid the highest bidder wins the bidding.
  /// </summary>
  public static IReadOnlyList<object> Decide(PlaceBid command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (state.Stage != GameStage.Bidding)
      return [new WrongStage(GameStage.Bidding, state.Stage)];

    if (player.Seat != state.CurrentSeat)
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    if (!Enum.IsDefined(command.Bid))
      return [new UnknownBid(command.Bid)];

    // Extension point for Hoss / Double Hoss (rules 1, 5–8): a Hoss ends bidding at once, except for the
    // dealer's Double Hoss overcall. Replace this with the Hoss flow.
    if (command.Bid is Bid.Hoss or Bid.DoubleHoss)
      return [new HossNotSupportedYet(command.Bid)];

    var highest = state.Bids.Select(b => b.Bid).DefaultIfEmpty(Bid.Pass).Max();
    if (command.Bid != Bid.Pass && command.Bid <= highest)
      return [new BidTooLow(command.Bid, highest)];

    var isDealer = player.Seat == state.Dealer;
    if (command.Bid == Bid.Pass && isDealer && highest == Bid.Pass)
      return [new DealerMustBid(command.PlayerId)];

    var placed = new V1.BidPlaced(command.PlayerId, command.Bid);
    if (state.Bids.Count + 1 < Seat.Count)
      return [placed];

    // Bids strictly increase, so the highest is unique; the stuck dealer guarantees it is not a Pass.
    var winner = state.Bids.Select(b => (b.PlayerId, b.Bid)).Append((command.PlayerId, command.Bid)).MaxBy(b => b.Bid);
    return [placed, new V1.BiddingWon(winner.PlayerId, winner.Bid)];
  }
}
