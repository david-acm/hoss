using Hoss.Domain;
using Hoss.Features.DealHand;

namespace Hoss.Tests.Features.DealHand;

// Ports ShufflingServiceShould with a seeded RNG instead of a mocked one.
public class ShufflerShould
{
  [Fact]
  public void Return_every_card_exactly_once() =>
    new Shuffler(new Random(7)).Shuffle(Deck.All).Should().BeEquivalentTo(Deck.All);

  [Fact]
  public void Shuffle_the_same_way_for_the_same_seed() =>
    new Shuffler(new Random(7)).Shuffle(Deck.All).Should().Equal(new Shuffler(new Random(7)).Shuffle(Deck.All));

  [Fact]
  public void Change_the_order() =>
    new Shuffler(new Random(7)).Shuffle(Deck.All).Should().NotEqual(Deck.All);

  [Fact]
  public void Leave_the_input_untouched()
  {
    var cards = Deck.All.ToList();

    new Shuffler(new Random(7)).Shuffle(cards);

    cards.Should().Equal(Deck.All);
  }
}
