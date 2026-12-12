using Hoss.Domain;
using Hoss.Features.DealHand;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.DealHand;

// Ports StartNewShould.* and BidShould.PlayerOrderShouldBeCorrect: a fixed deck replaces the shuffle mock.
public class DealHandDeciderShould
{
  private static IReadOnlyList<object> Deal(HossGame state, PlayerId dealer, IReadOnlyList<Card>? deck = null) =>
    DealHandDecider.Decide(new Hoss.Features.DealHand.DealHand(dealer), deck ?? Deck.All, state);

  [Fact]
  public void Deal_six_cards_a_seat_one_at_a_time_starting_left_of_the_dealer() =>
    Deal(Given(ReadyToDeal), Bob).Should().BeEquivalentTo(
      [new V1.HandDealt(1, new Seat(1), FirstHands)],
      o => o.WithStrictOrdering());

  [Fact]
  public void Deal_every_card_of_the_shuffled_deck_exactly_once()
  {
    var shuffled = Deck.All.Reverse().ToList();

    var dealt = Deal(Given(ReadyToDeal), Bob, shuffled).OfType<V1.HandDealt>().Single();

    dealt.Hands.Select(h => h.Seat).Should().Equal(Seat.All);
    dealt.Hands.Should().AllSatisfy(h => h.Cards.Should().HaveCount(6));
    dealt.Hands.SelectMany(h => h.Cards).Should().BeEquivalentTo(Deck.All);
    dealt.Hands.Single(h => h.Seat == new Seat(2)).Cards[0].Should().Be(shuffled[0]);
  }

  [Fact]
  public void Deal_the_next_hand_from_the_next_dealer()
  {
    var nextHand = Given(Bidding).NextHand();   // the end of hand 1 passes the deal to Cid (seat 2)

    var dealt = Deal(nextHand, Cid).OfType<V1.HandDealt>().Single();

    dealt.HandNumber.Should().Be(2);
    dealt.Dealer.Should().Be(new Seat(2));
    dealt.Hands.Single(h => h.Seat == new Seat(3)).Cards[0].Should().Be(Deck.All[0]);
  }

  [Fact]
  public void Let_only_the_dealer_deal() =>
    Deal(Given(ReadyToDeal), Ann).Should().Equal(new NotDealer(Ann, new Seat(1)));

  [Fact]
  public void Reject_someone_who_is_not_seated() =>
    Deal(Given(ReadyToDeal), new PlayerId(9)).Should().Equal(new PlayerNotInGame(new PlayerId(9)));

  [Fact]
  public void Reject_dealing_before_everyone_is_ready() =>
    Deal(Given([.. FullTable, Ready(1), Ready(2), Ready(3)]), Bob)
      .Should().Equal(new WrongStage(GameStage.ReadyToDeal, GameStage.Lobby));

  [Fact]
  public void Reject_dealing_a_hand_twice() =>
    Deal(Given(Bidding), Bob).Should().Equal(new WrongStage(GameStage.ReadyToDeal, GameStage.Bidding));

  [Fact]
  public void Refuse_a_deck_that_is_not_the_24_cards() =>
    FluentActions.Invoking(() => Deal(Given(ReadyToDeal), Bob, [.. Deck.All.Skip(1), Deck.All[1]]))
      .Should().Throw<ArgumentException>();
}
