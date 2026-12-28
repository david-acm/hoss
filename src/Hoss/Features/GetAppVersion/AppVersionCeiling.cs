using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Hoss.Features.GetAppVersion;

/// <summary>
/// Issue #414: the newest iOS version released in the App Store caps the update prompts. Every build of one version, in
/// TestFlight and in the App Store, reports the same <c>CFBundleShortVersionString</c>, so a threshold above the newest
/// release would prompt every player, the newest build included, and a <c>Mandatory</c> one would lock them all out.
/// Such a threshold (<c>Recommended</c> or <c>Mandatory</c>) is left out of the answer and logged once per key and value
/// (in memory: a restart logs it again). A missing or malformed one passes through: the app already ignores it.
/// </summary>
public sealed partial class AppVersionCeiling(ILogger<AppVersionCeiling> log)
{
  /// <summary>
  /// The newest version released in the App Store. Raise it in the PR that records a new version's baseline, once that
  /// version is live (docs/ios-release.md#releasing, step 7); only then can a threshold ask for it.
  /// </summary>
  public const string Released = "1.0.1";

  private readonly ConcurrentDictionary<(string Key, string Value), byte> _warned = new();

  public AppVersionPolicy Apply(AppVersionPolicy configured) =>
    new(Cap(AppVersionPolicy.RecommendedKey, configured.Recommended),
        Cap(AppVersionPolicy.MandatoryKey, configured.Mandatory));

  private string? Cap(string key, string? configured)
  {
    var capped = AppVersion.AtMost(configured, Released);
    if (capped is null && configured is not null && _warned.TryAdd((key, configured), 0))
      Ignored(log, key, configured, Released);
    return capped;
  }

  [LoggerMessage(Level = LogLevel.Warning, Message = "{Key} is {Configured}, above the newest App Store version {Released}: ignored until that version is released (docs/ios-release.md#update-prompts-363)")]
  private static partial void Ignored(ILogger log, string key, string configured, string released);
}
