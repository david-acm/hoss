using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>The four suits. Clubs/Spades are black and Diamonds/Hearts red — the pairs the left bar uses.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Suit>))]
public enum Suit
{
  Clubs,
  Diamonds,
  Hearts,
  Spades,
}
