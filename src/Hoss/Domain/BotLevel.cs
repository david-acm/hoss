using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>How well a bot plays. Chosen per bot when it is seated (docs/decisions/0003-bots.md).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BotLevel>))]
public enum BotLevel
{
  /// <summary>A beginner: a random legal move for every decision.</summary>
  Easy,

  /// <summary>A steadier player that follows simple heuristics. Until they are written it plays like <see cref="Easy"/>.</summary>
  Medium,
}
