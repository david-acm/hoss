using System.Globalization;

namespace Hoss.Ui.WhatsNew;

/// <summary>
/// Reads one release note's markdown: a front matter block between two <c>---</c> lines of <c>key: value</c> lines
/// (<c>id</c>, <c>title</c>, <c>audience</c>, <c>flag</c>; any other key, such as <c>testers</c>, is ignored; a value may be quoted
/// and may end in a YAML <c># comment</c>), then the body as plain text, paragraphs separated by blank lines. Pure.
/// </summary>
public static class ReleaseNoteParser
{
  private const string Fence = "---";

  /// <summary>The note in <paramref name="text"/>, or null when it has no front matter, id or title.</summary>
  public static ReleaseNote? Parse(string text)
  {
    var lines = text.TrimStart('﻿').ReplaceLineEndings("\n").Split('\n');
    var start = Array.FindIndex(lines, l => l.Trim().Length > 0);
    if (start < 0 || lines[start].Trim() != Fence)
      return null;
    var end = Array.FindIndex(lines, start + 1, l => l.Trim() == Fence);
    if (end < 0)
      return null;

    var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    foreach (var line in lines[(start + 1)..end])
    {
      var colon = line.IndexOf(':');
      if (colon > 0)
        fields.TryAdd(line[..colon].Trim(), Value(line[(colon + 1)..]));
    }

    if (!fields.TryGetValue("id", out var id) || id.Length == 0 || !fields.TryGetValue("title", out var title) || title.Length == 0)
      return null;
    var flag = fields.GetValueOrDefault("flag", "");
    return new ReleaseNote(id, DateOf(id), title, fields.GetValueOrDefault("audience", ""), Paragraphs(lines[(end + 1)..]),
      flag.Length > 0 ? flag : null);
  }

  /// <summary>A value without its YAML comment (a <c>#</c> after white space) and its quotes.</summary>
  private static string Value(string raw)
  {
    var value = raw.Trim();
    if (value.Length >= 2 && (value[0] is '"' or '\'') && value.IndexOf(value[0], 1) is var close and > 0)
      return value[1..close];
    for (var i = 1; i < value.Length; i++)
      if (value[i] == '#' && char.IsWhiteSpace(value[i - 1]))
        return value[..i].Trim();
    return value;
  }

  /// <summary>The date an id starts with (<c>2026-12-14-…</c>), or null.</summary>
  public static DateOnly? DateOf(string id) =>
    id.Length >= 10 && DateOnly.TryParseExact(id[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
      ? date
      : null;

  private static List<string> Paragraphs(IEnumerable<string> body)
  {
    var paragraphs = new List<string>();
    var current = new List<string>();
    foreach (var line in body.Append(""))
    {
      if (line.Trim().Length > 0)
      {
        current.Add(line.Trim());
      }
      else if (current.Count > 0)
      {
        paragraphs.Add(string.Join(' ', current));
        current.Clear();
      }
    }
    return paragraphs;
  }
}
