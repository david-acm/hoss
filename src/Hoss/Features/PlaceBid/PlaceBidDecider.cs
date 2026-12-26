using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlaceBid;

public static class PlaceBidDecider
{
  /// <summary>
  /// Once round the table, starting left of the dealer; the dealer bids last (rule 10). A bid is Pass or
  /// strictly higher than every earlier bid. If the first three pass, the dealer must bid (rule 4). After
  /// the dealer's bid the highest bidder wins the bidding. A Hoss stops the round: the other three players,
  /// the caller's partner included, are asked at the same time, each to answer once, in either order and even if they have already bid, with Pass or
  /// the Double Hoss overcall (rules 5, 6). When several go Double Hoss, the last one gets it (<see cref="BidOrder"/>);
  /// two answers sent together are taken in the order the game's stream accepts them, and a player who lets the time run
  /// out passes (<see cref="TimeUp"/>).
  /// A Hoss or Double Hoss winner goes alone and their partner sits out (<see cref="V1.PlayingAlone"/>).
  /// A Hoss keeps <paramref name="hossAnswerSeconds"/>, the time to answer in force (<see cref="HossAnswerTime"/>).
  /// </summary>
  public static IReadOnlyList<object> Decide(PlaceBid command, HossGame state, int? hossAnswerSeconds = null)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (Seating.Refuse(player) is { } waiting)
      return [waiting];

    if (state.Stage != GameStage.Bidding)
      return [new WrongStage(GameStage.Bidding, state.Stage)];

    if (!state.ToMove.Contains(player.Seat))
      return [new NotYourTurn(command.PlayerId, state.CurrentSeat!.Value)];

    return Place(player, command.Bid, state, hossAnswerSeconds);
  }

  /// <summary>
  /// The time to answer a Hoss is up (<see cref="HossGame.AnswerSeconds"/>): every player who has not answered passes,
  /// one who left the table included, so the bidding ends. Nothing when no Hoss waits for an answer.
  /// </summary>
  public static IReadOnlyList<object> TimeUp(HossGame state)
  {
    var events = new List<object>();
    if (!state.AnsweringAHoss)
      return events;
    foreach (var seat in state.ToMove)
    {
      var passed = Place(state.Players.Single(p => p.Seat == seat), Bid.Pass, state);
      state = HossGame.Fold(state, passed);
      events.AddRange(passed);
    }
    return events;
  }

  private static IReadOnlyList<object> Place(SeatedPlayer player, Bid bid, HossGame state, int? hossAnswerSeconds = null)
  {
    var isDealer = player.Seat == state.Dealer;
    if (BidRules.Reject(player.Id, bid, isDealer, state.Bids.Select(b => b.Bid)) is { } refused)
      return [refused];

    var placed = new V1.BidPlaced(player.Id, bid) { AnswerSeconds = bid == Bid.Hoss ? hossAnswerSeconds : null };
    var bids = state.Apply(placed).Bids;
    if (BidOrder.Asked(state.Dealer!.Value, bids).Count > 0)
      return [placed];

    var winner = BidOrder.Winner(bids);
    var won = new V1.BiddingWon(winner.PlayerId, winner.Bid);
    if (winner.Bid is not (Bid.Hoss or Bid.DoubleHoss))
      return [placed, won];

    return [placed, won, new V1.PlayingAlone(winner.PlayerId, ActiveSeats.ForLonePlayer(winner.Seat).SittingOut!.Value)];
  }
}
