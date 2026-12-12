using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlaceBid;

public static class PlaceBidDecider
{
  /// <summary>
  /// Once round the table, starting left of the dealer; the dealer bids last (rule 10). A bid is Pass or
  /// strictly higher than every earlier bid. If the first three pass, the dealer must bid (rule 4). After
  /// the dealer's bid the highest bidder wins the bidding. A Hoss ends bidding at once, except that a
  /// dealer on the other team still gets the last word: Pass, or the Double Hoss overcall (rules 5, 6).
  /// A Hoss or Double Hoss winner goes alone and their partner sits out (<see cref="V1.PlayingAlone"/>).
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

    var isDealer = player.Seat == state.Dealer;
    if (command.Bid == Bid.DoubleHoss && !(isDealer && state.Bids.Any(b => b.Bid == Bid.Hoss)))
      return [new DoubleHossNotAllowed(command.PlayerId)];

    var highest = state.Bids.Select(b => b.Bid).DefaultIfEmpty(Bid.Pass).Max();
    if (command.Bid != Bid.Pass && command.Bid <= highest)
      return [new BidTooLow(command.Bid, highest)];

    if (command.Bid == Bid.Pass && isDealer && highest == Bid.Pass)
      return [new DealerMustBid(command.PlayerId)];

    // The dealer bids last, so their bid always ends bidding. A Hoss ends it at once too (rule 6) unless
    // the dealer is on the other team: then the turn jumps to the dealer for the overcall (rule 5).
    var placed = new V1.BidPlaced(command.PlayerId, command.Bid);
    var dealerIsPartner = state.Dealer is { } dealer && dealer.Team == player.Team;
    if (!isDealer && !(command.Bid == Bid.Hoss && dealerIsPartner))
      return [placed];

    // Bids strictly increase, so the highest is unique; the stuck dealer guarantees it is not a Pass.
    var winner = state.Bids.Select(b => (b.PlayerId, b.Bid)).Append((command.PlayerId, command.Bid)).MaxBy(b => b.Bid);
    var won = new V1.BiddingWon(winner.PlayerId, winner.Bid);
    if (winner.Bid is not (Bid.Hoss or Bid.DoubleHoss))
      return [placed, won];

    var lone = state.Player(winner.PlayerId)!.Seat;
    return [placed, won, new V1.PlayingAlone(winner.PlayerId, ActiveSeats.ForLonePlayer(lone).SittingOut!.Value)];
  }
}
