namespace Hoss.Ui;

public sealed class ExternalLinks(ApiAddress api, Func<Uri, Task>? open = null)
{
  public ApiAddress Api => throw new NotImplementedException($"{api}{open}");
}
