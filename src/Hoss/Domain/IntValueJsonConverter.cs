using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>
/// Writes an int-wrapping value type as a bare JSON number, so events, the snapshot and HTTP DTOs
/// all store <c>3</c> rather than <c>{"value":3}</c>. As a dictionary key it is the number as a string
/// (<c>{"2": ...}</c>), which is how <see cref="HossGame.Hands"/> is keyed by seat.
/// </summary>
public abstract class IntValueJsonConverter<T>(Func<int, T> wrap, Func<T, int> unwrap) : JsonConverter<T>
{
  public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
    wrap(reader.GetInt32());

  public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
    writer.WriteNumberValue(unwrap(value));

  public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
    wrap(int.Parse(reader.GetString()!, CultureInfo.InvariantCulture));

  public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
    writer.WritePropertyName(unwrap(value).ToString(CultureInfo.InvariantCulture));
}
