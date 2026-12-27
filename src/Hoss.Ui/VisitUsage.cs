using System.Net.Http.Json;
using Hoss.Features.Usage;

namespace Hoss.Ui;

/// <summary>
/// What this visit reports of how Hoss is used (docs/telemetry.md#usage-events): names from a fixed list, some of them once
/// a visit, and what it takes to tell (the page the visit opened on, the flags it has seen). One per visit (scoped). It
/// knows nothing of the game.
/// </summary>
public sealed class VisitUsage(VisitClient client)
{
  /// <summary>
  /// Reports a usage event of this visit (<c>POST api/usage</c>, docs/telemetry.md): one name from the fixed list, the flag
  /// for a flag seen. Returns whether the server took it; a failure never reaches the page (nothing depends on it).
  /// </summary>
  public async Task<bool> SendUsageAsync(UsageEvent usage, string? flag = null, CancellationToken ct = default)
  {
    try
    {
      using var response = await client.Http.PostAsJsonAsync(SendUsage.Route.TrimStart('/'), new SendUsage(client.VisitId, usage, flag), ct);
      return response.IsSuccessStatusCode;
    }
    catch (Exception e) when (VisitClient.Dropped(e))
    {
      return false;
    }
  }

  private readonly HashSet<UsageEvent> _sentOnce = [];

  /// <summary>Reports <paramref name="usage"/> once this visit: a second call sends nothing.</summary>
  public Task SendUsageOnceAsync(UsageEvent usage)
  {
    lock (_sentOnce)
    {
      if (!_sentOnce.Add(usage))
        return Task.CompletedTask;
    }

    return SendUsageAsync(usage);
  }

  /// <summary>The page this visit opened on (its path, no query), set once by <see cref="Arrive"/>.</summary>
  private string? _firstPage;

  /// <summary>Notes the page the visit opened on (<c>Layout/VisitKeeper</c>); later pages change nothing.</summary>
  public void Arrive(string path) => _firstPage ??= PathOf(path);

  /// <summary>Whether this visit opened on <paramref name="path"/> (an invite link's lobby, say), query aside.</summary>
  public bool ArrivedAt(string path) => _firstPage is { } first && first == PathOf(path);

  private static string PathOf(string path) => path.Split('?', '#')[0].Trim('/');

  private readonly Dictionary<string, bool> _flagsSeen = [];

  /// <summary>
  /// Reports which feature flags this visit sees (<see cref="UsageEvent.FlagOn"/> / <see cref="UsageEvent.FlagOff"/>), each
  /// once a visit, and again only if it is switched while the visit lasts.
  /// </summary>
  public async Task SeeFlagsAsync(IReadOnlyDictionary<string, bool> flags, CancellationToken ct = default)
  {
    foreach (var (name, on) in flags)
    {
      lock (_flagsSeen)
      {
        if (_flagsSeen.TryGetValue(name, out var seen) && seen == on)
          continue;
        _flagsSeen[name] = on;
      }

      await SendUsageAsync(on ? UsageEvent.FlagOn : UsageEvent.FlagOff, name, ct);
    }
  }
}
