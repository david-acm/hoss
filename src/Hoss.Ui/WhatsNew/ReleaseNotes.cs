using System.Reflection;
using Hoss.Features.GetFeatures;

namespace Hoss.Ui.WhatsNew;

/// <summary>
/// The players' release notes built into this app (<c>release-notes/*.md</c> at the repository root, embedded in
/// Hoss.Ui by its project file), newest first: no server call, so the iOS app has them offline too. Testers' notes are
/// left out. A device remembers what it has seen as <see cref="SeenMark"/>: the ids of the newest day's notes, so a note
/// added later that same day still counts as new (<see cref="NewSince"/>).
/// </summary>
public sealed class ReleaseNotes
{
  /// <summary>The embedded notes' resource names start with this (Hoss.Ui.csproj's LogicalName).</summary>
  public const string ResourcePrefix = "ReleaseNotes/";

  public ReleaseNotes(IEnumerable<ReleaseNote> notes) =>
    All = [.. notes.Where(n => n.ForPlayers).OrderByDescending(n => n.Date).ThenByDescending(n => n.Id, StringComparer.Ordinal)];

  /// <summary>Every players' note, newest first (by the id's date, then by id).</summary>
  public IReadOnlyList<ReleaseNote> All { get; }

  /// <summary>
  /// The notes a device that has <paramref name="seen"/> these ids (a stored <see cref="SeenMark"/>) has not seen: every
  /// note after the newest day among them, and that day's notes it does not name. Ids that name no dated note are ignored.
  /// </summary>
  public IReadOnlyList<ReleaseNote> NewSince(IReadOnlySet<string> seen)
  {
    var newestSeen = seen.Select(ReleaseNoteParser.DateOf).Max();
    return newestSeen is null
      ? All
      : [.. All.Where(n => n.Date > newestSeen || (n.Date == newestSeen && !seen.Contains(n.Id)))];
  }

  /// <summary>What a device stores once it has seen the notes: the newest day's ids, space-separated ("" without notes).</summary>
  public string SeenMark => All.Count == 0 ? "" : string.Join(' ', All.TakeWhile(n => n.Date == All[0].Date).Select(n => n.Id));

  /// <summary>The notes players see while <paramref name="flags"/> are as they are now.</summary>
  public ReleaseNotes Shown(FeatureFlags flags) => throw new NotImplementedException();

  /// <summary>The notes in <paramref name="texts"/> (each one file's markdown); a text that is no note is skipped.</summary>
  public static ReleaseNotes From(IEnumerable<string> texts) =>
    new(texts.Select(ReleaseNoteParser.Parse).OfType<ReleaseNote>());

  /// <summary>The notes embedded in this assembly at build time.</summary>
  public static ReleaseNotes Embedded()
  {
    var assembly = typeof(ReleaseNotes).Assembly;
    return From(assembly.GetManifestResourceNames()
      .Where(name => name.StartsWith(ResourcePrefix, StringComparison.Ordinal) && name.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
      .Select(name => Read(assembly, name)));
  }

  private static string Read(Assembly assembly, string name)
  {
    using var stream = assembly.GetManifestResourceStream(name)!;
    using var reader = new StreamReader(stream);
    return reader.ReadToEnd();
  }
}
