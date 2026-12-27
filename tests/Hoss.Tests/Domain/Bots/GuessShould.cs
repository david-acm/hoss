using Hoss.Domain;
using Hoss.Domain.Bots;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Domain.Bots;

/// <summary>How Hard deals the cards it cannot see (<see cref="Guess"/>) when what the seats have shown cannot all hold.</summary>
public class GuessShould
{
  [Fact]
  public async Task Deal_every_card_when_no_deal_fits_what_the_seats_have_shown()
  {
    var table = TrumpTable.For(Suit.Spades);
    var unseen = CardBits.Mask(Cards("AS KS QS AH KH QH"));
    var noSpades = 1 << table.EffectiveSuit[CardBits.Index(Cards("AS").Single())];
    int[] hands = [CardBits.Mask(Cards("9C 10C")), 0, 0, 0];

    // Three spades, and nobody left to hold them: a turn must not try for ever.
    await Task.Run(() => Guess.Deal(hands, unseen, [0, 2, 2, 2], [0, noSpades, noSpades, noSpades], table, new Random(1)))
      .WaitAsync(TimeSpan.FromSeconds(30));

    hands[0].Should().Be(CardBits.Mask(Cards("9C 10C")), "its own hand is known");
    hands[1..].Should().OnlyContain(hand => CardBits.Indices(hand).Count() == 2);
    (hands[1] | hands[2] | hands[3]).Should().Be(unseen);
  }
}
