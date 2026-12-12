using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>
/// A playing card. Its stable short form — rank code + suit letter, e.g. <c>JS</c>, <c>10H</c>, <c>9C</c> —
/// is what JSON, URLs and logs use.
/// </summary>
[JsonConverter(typeof(CardJsonConverter))]
public sealed record Card(Rank Rank, Suit Suit)
{
  private static readonly string[] RankCodes = ["9", "10", "J", "Q", "K", "A"];   // indexed by Rank
  private const string SuitCodes = "CDHS";                                          // indexed by Suit

  public override string ToString() => RankCodes[(int)Rank] + SuitCodes[(int)Suit];

  public static Card Parse(string text) =>
    TryParse(text, out var card) ? card : throw new FormatException($"'{text}' is not a card (expected e.g. JS, 10H, 9C).");

  public static bool TryParse([NotNullWhen(true)] string? text, [NotNullWhen(true)] out Card? card)
  {
    card = null;
    var trimmed = text?.Trim().ToUpperInvariant();
    if (trimmed is not { Length: >= 2 })
      return false;

    var suit = SuitCodes.IndexOf(trimmed[^1]);
    var rank = Array.IndexOf(RankCodes, trimmed[..^1]);
    if (suit < 0 || rank < 0)
      return false;

    card = new Card((Rank)rank, (Suit)suit);
    return true;
  }
}

public sealed class CardJsonConverter : JsonConverter<Card>
{
  public override Card Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
    Card.TryParse(reader.GetString(), out var card)
      ? card
      : throw new JsonException($"'{reader.GetString()}' is not a card (expected e.g. JS, 10H, 9C).");

  public override void Write(Utf8JsonWriter writer, Card value, JsonSerializerOptions options) =>
    writer.WriteStringValue(value.ToString());
}
