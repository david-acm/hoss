namespace Hoss.Ui;

/// <summary>
/// How the lobby's INVITE hands the table's link to the system share sheet (Components/InviteLinks). On the web the
/// page calls the browser's Web Share API itself, inside the tap (a share needs the user's gesture), and INVITE only
/// shows where the browser has one. A host whose web view has none (the iOS app's WKWebView) passes
/// <paramref name="share"/>, its own share sheet, as it passes <see cref="ExternalLinks"/> its opener.
/// </summary>
public sealed class Sharing(Func<Uri, string, Task>? share = null)
{
  /// <summary>The host shares (the app); otherwise the browser does, if it can.</summary>
  public bool ByHost => share is not null;

  /// <summary>Hands <paramref name="link"/> to the host's share sheet; the web never calls this.</summary>
  public Task ShareAsync(Uri link, string title) => share is null ? Task.CompletedTask : share(link, title);
}
