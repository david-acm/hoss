namespace Hoss.Features.GetAppVersion;

/// <summary>
/// Pure iOS version parsing and threshold comparison (issue #363). Parses 1 to 4 dot-separated non-negative numeric
/// segments (with an optional leading <c>v</c>) and treats omitted trailing segments as zero (<c>1.2 == 1.2.0</c>).
/// Any missing or malformed version fails open so players are never locked out by a bad configuration value.
/// </summary>
public static class AppVersion
{
  public static bool TryParse(string? raw, out int[] parts)
  {
    parts = [];
    if (string.IsNullOrWhiteSpace(raw))
      return false;

    var trimmed = raw.Trim();
    if (trimmed.Length > 1 && (trimmed[0] == 'v' || trimmed[0] == 'V'))
      trimmed = trimmed[1..];

    var segments = trimmed.Split('.');
    if (segments.Length is < 1 or > 4)
      return false;

    var parsed = new int[segments.Length];
    for (var i = 0; i < segments.Length; i++)
    {
      var segment = segments[i];
      if (segment.Length == 0 || !segment.All(char.IsAsciiDigit) || !int.TryParse(segment, out var value) || value < 0)
        return false;
      parsed[i] = value;
    }

    parts = parsed;
    return true;
  }

  public static int Compare(int[] left, int[] right)
  {
    var length = Math.Max(left.Length, right.Length);
    for (var i = 0; i < length; i++)
    {
      var a = i < left.Length ? left[i] : 0;
      var b = i < right.Length ? right[i] : 0;
      if (a != b)
        return a.CompareTo(b);
    }

    return 0;
  }

  public static AppUpdateKind Evaluate(string? installedVersion, AppVersionPolicy? policy)
  {
    if (policy is null || !TryParse(installedVersion, out var installed))
      return AppUpdateKind.None;

    if (TryParse(policy.Mandatory, out var mandatory) && Compare(installed, mandatory) < 0)
      return AppUpdateKind.Mandatory;

    if (TryParse(policy.Recommended, out var recommended) && Compare(installed, recommended) < 0)
      return AppUpdateKind.Recommended;

    return AppUpdateKind.None;
  }

  /// <summary>
  /// Issue #414: <paramref name="threshold"/> when it is at or below <paramref name="ceiling"/>, else null. A missing or
  /// malformed threshold comes back as it is (the app already fails open on it).
  /// </summary>
  public static string? AtMost(string? threshold, string ceiling) =>
    TryParse(threshold, out var wanted) && TryParse(ceiling, out var highest) && Compare(wanted, highest) > 0
      ? null
      : threshold;

  public static bool SameVersion(string? left, string? right) =>
    TryParse(left, out var a) && TryParse(right, out var b) && Compare(a, b) == 0;
}
