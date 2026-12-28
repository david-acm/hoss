using System.Net.Http.Json;
using Hoss.Features.GetAppVersion;
using Hoss.Features.GetFeatures;

namespace Hoss.Ui;

/// <summary>
/// The iOS app's reads of the server's settings, one per circuit (scoped): the feature flags
/// (<c>Layout/FeatureFlagsKeeper</c>) and the app version thresholds (<c>Layout/AppVersionPrompt</c>). It keeps nothing,
/// and a server that can't be reached answers null.
/// </summary>
public sealed class ServerSettingsClient(VisitClient client, TimeProvider? clock = null)
{
  /// <summary>How long the version check may take: after that the app goes on without an answer.</summary>
  private static readonly TimeSpan VersionLimit = TimeSpan.FromSeconds(5);

  private readonly TimeProvider _clock = clock ?? TimeProvider.System;

  /// <summary>
  /// The server's feature flags (<c>GET api/features</c>, docs/feature-flags.md): what the iOS app reads at launch and
  /// on coming back to the foreground. Null when the server can't be reached or answers anything else.
  /// </summary>
  public async Task<IReadOnlyDictionary<string, bool>?> ReadFeaturesAsync(CancellationToken ct = default)
  {
    try
    {
      using var response = await client.Http.GetAsync(HossFeatures.Route.TrimStart('/'), ct);
      return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<Dictionary<string, bool>>(ct) : null;
    }
    catch (Exception e) when (VisitClient.Dropped(e) || e is System.Text.Json.JsonException or NotSupportedException)
    {
      return null;
    }
  }

  /// <summary>
  /// The server's iOS app version thresholds (<c>GET api/app-version</c>, issue 363): what the iOS app reads at launch
  /// and on resume. Fails open (returns null) on network errors, timeouts, non-success status codes, or invalid JSON.
  /// </summary>
  public async Task<AppVersionPolicy?> ReadAppVersionAsync(CancellationToken ct = default)
  {
    using var limit = new CancellationTokenSource(VersionLimit, _clock);
    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, limit.Token);
    try
    {
      using var response = await client.Http.GetAsync(AppVersionPolicy.Route.TrimStart('/'), timeout.Token);
      return response.IsSuccessStatusCode ? await response.Content.ReadFromJsonAsync<AppVersionPolicy>(timeout.Token) : null;
    }
    catch (Exception e) when (VisitClient.Dropped(e) || e is OperationCanceledException or System.Text.Json.JsonException or NotSupportedException)
    {
      return null;
    }
  }
}
