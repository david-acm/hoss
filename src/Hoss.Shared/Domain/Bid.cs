using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>A bid. The value is its strength: a non-pass bid must be strictly higher than every earlier bid.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Bid>))]
public enum Bid
{
  Pass = 0,
  One = 1,
  Two = 2,
  Three = 3,
  Four = 4,
  Five = 5,
  Six = 6,

  /// <summary>Going alone (rules 1, 6, 7, 8): the partner sits out.</summary>
  Hoss = 12,

  /// <summary>Another player's overcall of a Hoss (rule 5), the caller's partner included: they go alone instead, unless someone calls it later.</summary>
  DoubleHoss = 24,
}
