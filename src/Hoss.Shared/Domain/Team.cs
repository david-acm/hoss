using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>The two partnerships. NorthSouth sits in seats 0 and 2, EastWest in seats 1 and 3.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Team>))]
public enum Team
{
  NorthSouth,
  EastWest,
}
