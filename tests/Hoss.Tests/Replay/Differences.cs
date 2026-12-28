using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Hoss.Tests.Replay;

/// <summary>
/// Compares what today's code makes of a stored game with what was recorded. Every recorded field must still be there with
/// the same value, and a field that was empty must still be empty: the store leaves an empty field out, so one that today's
/// code forgot to clear shows only as a field too many. That is a difference when the version kept such a field at all
/// (<see cref="Fields"/> of its recordings); one it never had is new since, and no difference (<c>SampleCoverageShould</c>
/// asks for a sample that has it).
/// </summary>
public static partial class Differences
{
  /// <summary>Every place where <paramref name="today"/> differs from <paramref name="recorded"/>, one line each; none when they match.</summary>
  /// <param name="kept">The fields the recording version kept.</param>
  /// <param name="at">What <paramref name="recorded"/> is, where <paramref name="kept"/> names its fields that way (<c>bid_placed</c>).</param>
  public static IReadOnlyList<string> Between(JsonNode? recorded, JsonNode? today, IReadOnlySet<string> kept, string at = "")
  {
    var found = new List<string>();
    Compare(recorded, today, at, kept, found);
    return found;
  }

  /// <summary>Every field in <paramref name="node"/>, however deep: <c>players[].name</c>.</summary>
  public static IEnumerable<string> Fields(JsonNode? node, string at = "") => node switch
  {
    JsonObject fields => fields.SelectMany(field => Fields(field.Value, Join(at, field.Key)).Prepend(Join(at, field.Key))),
    JsonArray items => items.SelectMany(item => Fields(item, $"{at}[]")),
    _ => [],
  };

  private static void Compare(JsonNode? recorded, JsonNode? today, string at, IReadOnlySet<string> kept, List<string> found)
  {
    switch (recorded, today)
    {
      case (JsonObject was, JsonObject now):
        foreach (var (field, value) in was)
          Compare(value, now[field], Join(at, field), kept, found);
        found.AddRange(now.Where(field => !was.ContainsKey(field.Key) && kept.Contains(Index().Replace(Join(at, field.Key), "[]")))
          .Select(field => $"{Join(at, field.Key)}: recorded nothing, today {Text(field.Value)}"));
        break;
      case (JsonArray was, JsonArray now) when was.Count == now.Count:
        for (var i = 0; i < was.Count; i++)
          Compare(was[i], now[i], $"{at}[{i}]", kept, found);
        break;
      default:
        if (!JsonNode.DeepEquals(recorded, today))
          found.Add($"{at}: recorded {Text(recorded)}, today {Text(today)}");
        break;
    }
  }

  private static string Join(string at, string field) => at.Length == 0 ? field : $"{at}.{field}";

  private static string Text(JsonNode? node) => node?.ToJsonString() ?? "nothing";

  [GeneratedRegex(@"\[\d+\]")]
  private static partial Regex Index();
}
