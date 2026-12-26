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

  /// <summary>An opponent's overcall of a Hoss (rule 5): that opponent goes alone instead, unless the other one calls it later.</summary>
  DoubleHoss = 24,
}
