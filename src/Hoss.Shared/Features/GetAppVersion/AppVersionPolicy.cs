namespace Hoss.Features.GetAppVersion;

/// <summary>
/// Server-driven minimum iOS app versions (issue #363): configured via <c>Hoss:IosVersion:Recommended</c> and
/// <c>Hoss:IosVersion:Mandatory</c> (Azure App Configuration or host configuration) and exposed at
/// <c>GET /api/app-version</c>. Null means no threshold is active.
/// </summary>
public sealed record AppVersionPolicy(string? Recommended, string? Mandatory)
{
  public const string Route = "/api/app-version";
  public const string Section = "Hoss:IosVersion";
  public const string RecommendedKey = $"{Section}:Recommended";
  public const string MandatoryKey = $"{Section}:Mandatory";
}

public enum AppUpdateKind
{
  None,
  Recommended,
  Mandatory,
}
