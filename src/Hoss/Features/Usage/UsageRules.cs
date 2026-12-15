using Hoss.Features.GetFeatures;

namespace Hoss.Features.Usage;

/// <summary>What <c>POST /api/usage</c> accepts: an event from the fixed list, a visit, and a flag only on a flag seen.</summary>
public static class UsageRules
{
  public static bool Accepts(SendUsage usage) =>
    usage.VisitId != Guid.Empty && Enum.IsDefined(usage.Event) && usage.Event switch
    {
      UsageEvent.FlagOn or UsageEvent.FlagOff => usage.Flag is { } flag && HossFeatures.Defaults.ContainsKey(flag),
      _ => usage.Flag is null,
    };
}
