namespace Hoss.Ui.WhatsNew;

/// <summary>The players' release notes built into this app, newest first.</summary>
public sealed class ReleaseNotes
{
  public ReleaseNotes(IEnumerable<ReleaseNote> notes) => throw new NotImplementedException();

  public IReadOnlyList<ReleaseNote> All => throw new NotImplementedException();

  public IReadOnlyList<ReleaseNote> NewSince(IReadOnlySet<string> seen) => throw new NotImplementedException();

  public string SeenMark => throw new NotImplementedException();

  public static ReleaseNotes From(IEnumerable<string> texts) => throw new NotImplementedException();

  public static ReleaseNotes Embedded() => throw new NotImplementedException();
}
