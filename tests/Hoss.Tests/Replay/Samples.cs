using System.Collections.Concurrent;
using System.Text.Json.Nodes;

namespace Hoss.Tests.Replay;

/// <summary>The recorded samples: <c>Replay/Samples/&lt;release&gt;/&lt;name&gt;.json</c> (README.md there says what each release is).</summary>
public static class Samples
{
  /// <summary>The samples' folder in the repository: the tests read the files the recorder writes.</summary>
  public static string Folder { get; } = FindFolder();

  /// <summary>Every sample, as <c>&lt;release&gt;/&lt;name&gt;</c>.</summary>
  public static IReadOnlyList<string> All =>
    [.. Directory.EnumerateFiles(Folder, "*.json", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(Folder, f)[..^".json".Length].Replace('\\', '/')).Order(StringComparer.Ordinal)];

  public static TheoryData<string> Games => [.. All.Where(name => !IsFeedback(name))];

  public static TheoryData<string> Feedback => [.. All.Where(IsFeedback)];

  public static TheoryData<string> Everything => [.. All];

  public static bool IsFeedback(string name) => name.Contains("/feedback-", StringComparison.Ordinal);

  public static StoredSample Load(string name) => StoredSample.Parse(File.ReadAllText(Path.Join(Folder, $"{name}.json")));

  private static readonly ConcurrentDictionary<(string Release, bool Feedback, bool Events), IReadOnlySet<string>> Kept = new();

  /// <summary>The fields of the saved document that this sample's version kept: all that are filled in anywhere in its samples.</summary>
  public static IReadOnlySet<string> FieldsKept(string sample) => FieldsOf(sample, events: false, e => Differences.Fields(e.State));

  /// <summary>The same for its events' data, each under the event's alias: <c>bid_placed.answerSeconds</c>.</summary>
  public static IReadOnlySet<string> EventFieldsKept(string sample) =>
    FieldsOf(sample, events: true, e => Differences.Fields(JsonNode.Parse(e.Data), e.Alias));

  private static IReadOnlySet<string> FieldsOf(string sample, bool events, Func<StoredEvent, IEnumerable<string>> fields)
  {
    var release = sample[..(sample.IndexOf('/') + 1)];
    return Kept.GetOrAdd((release, IsFeedback(sample), events), kept => All
      .Where(name => name.StartsWith(kept.Release, StringComparison.Ordinal) && IsFeedback(name) == kept.Feedback)
      .SelectMany(name => Load(name).Events.SelectMany(fields)).ToHashSet());
  }

  /// <summary>The made-up seat token of a sample's player.</summary>
  public static string TokenOf(string name) => $"sample-token-of-{name}";

  private static string FindFolder()
  {
    for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
      if (File.Exists(Path.Join(dir.FullName, "Hoss.sln")))
        return Path.Join(dir.FullName, "tests", "Hoss.Tests", "Replay", "Samples");
    throw new InvalidOperationException("No Hoss.sln above the test binaries: run the tests from the repository.");
  }
}
