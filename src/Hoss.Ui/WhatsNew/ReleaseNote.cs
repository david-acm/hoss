namespace Hoss.Ui.WhatsNew;

/// <summary>
/// One release note from <c>release-notes/&lt;YYYY-MM-DD&gt;-&lt;slug&gt;.md</c> (front matter <c>id</c>, <c>title</c>,
/// <c>audience</c>, an optional <c>flag</c>, then one or two plain sentences): <paramref name="Date"/> comes from the id's
/// date prefix (null without one), <paramref name="Paragraphs"/> are the body's blank-line-separated paragraphs, each on
/// one line, and <paramref name="Flag"/> names the <c>HossFeatures</c> flag the note's feature is behind (null: none),
/// so players see the note only while that flag is on.
/// </summary>
public sealed record ReleaseNote(string Id, DateOnly? Date, string Title, string Audience, IReadOnlyList<string> Paragraphs, string? Flag = null)
{
  /// <summary>Only <c>audience: players</c> notes are shown in the app; <c>testers</c> notes never are.</summary>
  public bool ForPlayers => string.Equals(Audience, "players", StringComparison.OrdinalIgnoreCase);
}
