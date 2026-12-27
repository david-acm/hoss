using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hoss.Tests.Replay;

/// <summary>One stored event, and what the snapshot held after it.</summary>
/// <param name="Save">Which save stored it (1, 2, ...): the events of one move are stored together, and so is the snapshot after the last of them.</param>
/// <param name="Alias">The event's name in the store (<c>hand_dealt</c>).</param>
/// <param name="Data">The event's JSON, exactly as it was written.</param>
/// <param name="State">The whole snapshot after the event, as the version that recorded it wrote it.</param>
public sealed record StoredEvent(int Save, string Alias, string Data, JsonObject State);

/// <summary>
/// One stream as a released version of Hoss stored it: <c>Samples/&lt;release&gt;/&lt;name&gt;.json</c>, written only by
/// <c>SampleRecorder</c>. Each event is on its own line with the snapshot fields it changed (null: no longer there).
/// </summary>
public sealed record StoredSample(
  string Release, string Commit, string Stream, string Query, IReadOnlyDictionary<string, string> DotNetTypes, IReadOnlyList<StoredEvent> Events)
{
  private static readonly JsonSerializerOptions Readable = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

  /// <summary>The events of each save, in order: the store had a snapshot of the stream after the last event of each.</summary>
  public IEnumerable<IReadOnlyList<StoredEvent>> Saves => Events.GroupBy(e => e.Save).Select(IReadOnlyList<StoredEvent> (save) => [.. save]);

  public JsonObject FinalState => Events[^1].State;

  public static StoredSample Parse(string text)
  {
    using var document = JsonDocument.Parse(text);
    var file = document.RootElement;
    var events = new List<StoredEvent>();
    var state = new JsonObject();
    foreach (var line in file.GetProperty("events").EnumerateArray())
    {
      state = (JsonObject)state.DeepClone();
      foreach (var field in line.GetProperty("changed").EnumerateObject())
        if (field.Value.ValueKind == JsonValueKind.Null)
          state.Remove(field.Name);
        else
          state[field.Name] = JsonNode.Parse(field.Value.GetRawText());

      events.Add(new StoredEvent(line.GetProperty("save").GetInt32(), line.GetProperty("type").GetString()!, line.GetProperty("data").GetRawText(), state));
    }

    return new StoredSample(
      file.GetProperty("release").GetString()!, file.GetProperty("commit").GetString()!, file.GetProperty("stream").GetString()!,
      file.GetProperty("query").GetString()!,
      file.GetProperty("dotNetTypes").EnumerateObject().ToDictionary(t => t.Name, t => t.Value.GetString()!), events);
  }

  public string ToText()
  {
    var text = new StringBuilder("{\n");
    foreach (var (name, value) in new[] { ("release", Release), ("commit", Commit), ("stream", Stream), ("query", Query) })
      text.Append($"  \"{name}\": {JsonSerializer.Serialize(value, Readable)},\n");
    text.Append("  \"dotNetTypes\": {\n")
      .AppendJoin(",\n", DotNetTypes.OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"    \"{t.Key}\": {JsonSerializer.Serialize(t.Value, Readable)}"))
      .Append("\n  },\n  \"events\": [\n");

    var before = new JsonObject();
    var lines = new List<string>();
    foreach (var stored in Events)
    {
      lines.Add($"    {{\"save\":{stored.Save},\"type\":\"{stored.Alias}\",\"data\":{stored.Data},"
        + $"\"changed\":{Changes(before, stored.State).ToJsonString(Readable)}}}");
      before = stored.State;
    }

    return text.AppendJoin(",\n", lines).Append("\n  ]\n}\n").ToString();
  }

  private static JsonObject Changes(JsonObject before, JsonObject after)
  {
    var changed = new JsonObject();
    foreach (var (field, value) in after)
      if (!before.TryGetPropertyValue(field, out var old) || !JsonNode.DeepEquals(old, value))
        changed[field] = value!.DeepClone();
    foreach (var (field, _) in before)
      if (!after.ContainsKey(field))
        changed[field] = null;
    return changed;
  }
}
