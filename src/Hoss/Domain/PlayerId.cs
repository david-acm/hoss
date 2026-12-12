using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>A player's id within one game, assigned in join order (1, 2, 3, 4).</summary>
[JsonConverter(typeof(PlayerIdJsonConverter))]
public readonly record struct PlayerId(int Value)
{
  public override string ToString() => Value.ToString();
}

public sealed class PlayerIdJsonConverter() : IntValueJsonConverter<PlayerId>(v => new PlayerId(v), id => id.Value);
