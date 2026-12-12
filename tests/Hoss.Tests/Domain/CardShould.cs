using System.Text.Json;
using Hoss.Domain;

namespace Hoss.Tests.Domain;

public class CardShould
{
  [Theory]
  [InlineData(Rank.Jack, Suit.Spades, "JS")]
  [InlineData(Rank.Ten, Suit.Hearts, "10H")]
  [InlineData(Rank.Nine, Suit.Clubs, "9C")]
  [InlineData(Rank.Ace, Suit.Diamonds, "AD")]
  [InlineData(Rank.King, Suit.Clubs, "KC")]
  [InlineData(Rank.Queen, Suit.Hearts, "QH")]
  public void Format_as_rank_code_plus_suit_letter(Rank rank, Suit suit, string expected) =>
    new Card(rank, suit).ToString().Should().Be(expected);

  [Theory]
  [InlineData("JS", Rank.Jack, Suit.Spades)]
  [InlineData("10h", Rank.Ten, Suit.Hearts)]
  [InlineData(" 9C ", Rank.Nine, Suit.Clubs)]
  public void Parse_its_short_form(string text, Rank rank, Suit suit) =>
    Card.Parse(text).Should().Be(new Card(rank, suit));

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("8S")]
  [InlineData("JX")]
  [InlineData("J")]
  [InlineData("11H")]
  public void Reject_anything_that_is_not_a_hoss_card(string? text)
  {
    Card.TryParse(text, out _).Should().BeFalse();
    FluentActions.Invoking(() => Card.Parse(text!)).Should().Throw<FormatException>();
  }

  [Fact]
  public void Round_trip_through_every_card_of_the_deck()
  {
    foreach (var card in Deck.All)
      Card.Parse(card.ToString()).Should().Be(card);
  }

  [Fact]
  public void Serialize_to_json_as_its_short_form()
  {
    var json = JsonSerializer.Serialize(new[] { new Card(Rank.Jack, Suit.Spades), new Card(Rank.Ten, Suit.Hearts) });

    json.Should().Be("""["JS","10H"]""");
    JsonSerializer.Deserialize<Card[]>(json).Should().Equal(new Card(Rank.Jack, Suit.Spades), new Card(Rank.Ten, Suit.Hearts));
  }

  [Fact]
  public void Refuse_to_deserialize_an_unknown_card() =>
    FluentActions.Invoking(() => JsonSerializer.Deserialize<Card>("\"8S\"")).Should().Throw<JsonException>();
}
