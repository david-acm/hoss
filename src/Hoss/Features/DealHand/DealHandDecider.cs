using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.DealHand;

public static class DealHandDecider
{
  /// <summary>
  /// Only the dealer, only when ready to deal. All 24 cards go out one at a time, round-robin, starting
  /// left of the dealer: 6 each, no kitty (rule 4). The deck arrives already shuffled; every hand is
  /// recorded on the event, so replay never reshuffles.
  /// </summary>
  public static IReadOnlyList<object> Decide(DealHand command, IReadOnlyList<Card> shuffledDeck, HossGame state)
  {
    if (shuffledDeck.Count != Deck.Size || shuffledDeck.Distinct().Count() != Deck.Size)
      throw new ArgumentException($"A deal needs the {Deck.Size} distinct cards of the deck.", nameof(shuffledDeck));

    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (Seating.Refuse(player) is { } waiting)
      return [waiting];

    if (state.Stage != GameStage.ReadyToDeal)
      return [new WrongStage(GameStage.ReadyToDeal, state.Stage)];

    var dealer = state.Dealer!.Value;
    if (player.Seat != dealer)
      return [new NotDealer(command.PlayerId, dealer)];

    var hands = Seat.All.ToDictionary(
      seat => seat,
      IReadOnlyList<Card> (seat) => [.. shuffledDeck.Where((_, i) => (dealer.Number + 1 + i) % Seat.Count == seat.Number)]);

    return [new V1.HandDealt(state.HandNumber + 1, dealer, hands)];
  }
}
