using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>How well a bot plays, chosen per bot when it is seated.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BotLevel>))]
public enum BotLevel
{
  Easy,
  Medium,
}
