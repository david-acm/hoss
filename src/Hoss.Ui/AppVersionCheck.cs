namespace Hoss.Ui;

/// <summary>
/// Carries the native iOS app's installed version and resume notifications into <c>Layout/AppVersionPrompt</c>
/// (issue #363). On the web host <see cref="InstalledVersion"/> is null, so no version check runs.
/// </summary>
public sealed class AppVersionCheck(string? installedVersion = null)
{
  public string? InstalledVersion { get; } = string.IsNullOrWhiteSpace(installedVersion) ? null : installedVersion.Trim();

  public bool Enabled => InstalledVersion is not null;

  public event Action? Requested;

  public void Request() => Requested?.Invoke();
}
