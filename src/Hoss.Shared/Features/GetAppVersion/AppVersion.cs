namespace Hoss.Features.GetAppVersion;

/// <summary>Pure iOS version parsing and threshold comparison (issue #363).</summary>
public static class AppVersion
{
  public static AppUpdateKind Evaluate(string? installedVersion, AppVersionPolicy? policy) => AppUpdateKind.None;

  public static bool SameVersion(string? left, string? right) => false;
}
