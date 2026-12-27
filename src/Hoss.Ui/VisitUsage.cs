using Hoss.Features.Usage;

namespace Hoss.Ui;

/// <summary>What this visit reports of how Hoss is used (docs/telemetry.md#usage-events).</summary>
public sealed class VisitUsage
{
  public VisitUsage(VisitClient client) => _ = client;

  public Task<bool> SendUsageAsync(UsageEvent usage, string? flag = null, CancellationToken ct = default) => throw new NotImplementedException();

  public Task SendUsageOnceAsync(UsageEvent usage) => throw new NotImplementedException();

  public void Arrive(string path) => throw new NotImplementedException();

  public bool ArrivedAt(string path) => throw new NotImplementedException();

  public Task SeeFlagsAsync(IReadOnlyDictionary<string, bool> flags, CancellationToken ct = default) => throw new NotImplementedException();
}
