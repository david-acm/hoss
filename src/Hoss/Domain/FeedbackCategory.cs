using System.Text.Json.Serialization;

namespace Hoss.Domain;

/// <summary>What a player's feedback is about, as they picked it. Stored by name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FeedbackCategory>))]
public enum FeedbackCategory
{
  Bug,
  Idea,
  Other,
}
