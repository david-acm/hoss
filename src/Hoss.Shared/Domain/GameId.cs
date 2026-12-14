using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>The public game code. The event stream (and snapshot document) key is <c>hoss-{code}</c>.</summary>
[JsonConverter(typeof(GameIdJsonConverter))]
public readonly record struct GameId(int Value)
{
  public string StreamKey => StreamKeyFor(Value);

  public static string StreamKeyFor(int code) => $"hoss-{code}";

  public override string ToString() => Value.ToString();
}

public sealed class GameIdJsonConverter() : IntValueJsonConverter<GameId>(v => new GameId(v), id => id.Value);
