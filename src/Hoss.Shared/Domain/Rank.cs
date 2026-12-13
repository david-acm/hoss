using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>The six ranks of the 24-card deck. The ordinal is the natural strength (Nine lowest, Ace highest).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Rank>))]
public enum Rank
{
  Nine,
  Ten,
  Jack,
  Queen,
  King,
  Ace,
}
