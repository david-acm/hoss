using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>How well a bot plays, chosen per bot when it is seated.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BotLevel>))]
public enum BotLevel
{
  Easy,
  Medium,

  /// <summary>Counts cards and looks ahead (HardBot). Appended last: every member's name is what is stored.</summary>
  Hard,
}
