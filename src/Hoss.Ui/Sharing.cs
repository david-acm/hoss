namespace Hoss.Ui;

/// <summary>How the lobby hands its table link to a share sheet (red-commit stub).</summary>
public sealed class Sharing(Func<Uri, string, Task>? share = null)
{
  public bool ByHost => share is not null;

  public Task ShareAsync(Uri link, string title) => throw new NotImplementedException();
}
