using System.Text.Json.Nodes;

namespace Hoss.Tests.Replay;

/// <summary>
/// Compares what today's code makes of a stored game with what was recorded. Every recorded field must still be there with
/// the same value. A field today's code adds is no difference: that version did not keep it (<c>SampleCoverageShould</c>
/// asks for a sample that does).
/// </summary>
public static class Differences
{
  public static IReadOnlyList<string> Between(JsonNode? recorded, JsonNode? today, string at = "")
  {
    var found = new List<string>();
    Compare(recorded, today, at, found);
    return found;
  }

  private static void Compare(JsonNode? recorded, JsonNode? today, string at, List<string> found)
  {
    switch (recorded, today)
    {
      case (JsonObject was, JsonObject now):
        foreach (var (field, value) in was)
          Compare(value, now[field], at.Length == 0 ? field : $"{at}.{field}", found);
        break;
      case (JsonArray was, JsonArray now) when was.Count == now.Count:
        for (var i = 0; i < was.Count; i++)
          Compare(was[i], now[i], $"{at}[{i}]", found);
        break;
      default:
        if (!JsonNode.DeepEquals(recorded, today))
          found.Add($"{at}: recorded {Text(recorded)}, today {Text(today)}");
        break;
    }
  }

  private static string Text(JsonNode? node) => node?.ToJsonString() ?? "nothing";
}
