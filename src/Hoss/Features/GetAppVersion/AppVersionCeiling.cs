using Microsoft.Extensions.Logging;

namespace Hoss.Features.GetAppVersion;

/// <summary>
/// Issue #414: the newest iOS version released in the App Store caps the update prompts. Every build of one version, in
/// TestFlight and in the App Store, reports the same <c>CFBundleShortVersionString</c>, so a threshold above the newest
/// release would prompt every player, the newest build included, and a <c>Mandatory</c> one would lock them all out.
/// </summary>
public sealed partial class AppVersionCeiling(ILogger<AppVersionCeiling> log)
{
  /// <summary>The newest version released in the App Store. Raised when a new version goes live (docs/ios-release.md).</summary>
  public const string Released = "1.0";

  public AppVersionPolicy Apply(AppVersionPolicy configured)
  {
    _ = log;
    throw new NotImplementedException();
  }
}
