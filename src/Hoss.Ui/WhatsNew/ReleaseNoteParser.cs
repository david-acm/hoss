namespace Hoss.Ui.WhatsNew;

/// <summary>Reads one release note's markdown (front matter, then the body). Pure.</summary>
public static class ReleaseNoteParser
{
  /// <summary>The note in <paramref name="text"/>, or null when it has no front matter, id or title.</summary>
  public static ReleaseNote? Parse(string text) => throw new NotImplementedException();
}
