using Hoss.Domain;

namespace Hoss.Tests.Domain;

public class DeckShould
{
  [Fact]
  public void Hold_24_distinct_cards() =>
    Deck.All.Should().HaveCount(Deck.Size).And.OnlyHaveUniqueItems();

  [Fact]
  public void Hold_every_rank_nine_to_ace_in_every_suit()
  {
    foreach (var suit in Enum.GetValues<Suit>())
      Deck.All.Where(c => c.Suit == suit).Select(c => c.Rank)
        .Should().BeEquivalentTo(Enum.GetValues<Rank>());
  }
}
