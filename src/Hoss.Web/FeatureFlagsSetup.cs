using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Identity;
using Hoss.Features.GetFeatures;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;
using Microsoft.FeatureManagement;

namespace Hoss.Web;

/// <summary>
/// The feature flags (docs/feature-flags.md). With <c>AppConfiguration:Endpoint</c> set (Azure: the app setting the Bicep
/// writes), the flags come from the Azure App Configuration store, read with the app's managed identity (no key, no
/// connection string), with the environment's label (<c>AppConfiguration:Label</c>: <c>dev</c> on the dev site, none in
/// production), refreshed at most every <see cref="StoreRefresh"/>. Without it (local dev, tests, CI), or while the store
/// can't be reached, they come from the <c>FeatureManagement</c> configuration section, and a flag set nowhere is at its
/// default (<see cref="HossFeatures.Defaults"/>). Either way <see cref="FeatureFlagsRefresh"/> keeps the process's
/// <see cref="FeatureFlags"/> (the page's and <c>GET /api/features</c>'s) up to date.
/// </summary>
public static class FeatureFlagsSetup
{
  public const string Section = "AppConfiguration";

  /// <summary>How often the store is asked for changes at most: well inside the Free tier's 1,000 requests a day.</summary>
  public static readonly TimeSpan StoreRefresh = TimeSpan.FromMinutes(5);

  /// <summary>As <see cref="AddHossFeatureFlags(WebApplicationBuilder)"/>, reading the store with the given credential, over the given transport (tests).</summary>
  public static WebApplicationBuilder AddHossFeatureFlags(this WebApplicationBuilder builder, TokenCredential credential,
    HttpPipelineTransport? transport = null) => builder.AddHossFeatureFlags(() => credential, transport);

  public static WebApplicationBuilder AddHossFeatureFlags(this WebApplicationBuilder builder) =>
    builder.AddHossFeatureFlags(() => Credential(builder.Configuration["AZURE_CLIENT_ID"]));

  private static WebApplicationBuilder AddHossFeatureFlags(this WebApplicationBuilder builder, Func<TokenCredential> credential,
    HttpPipelineTransport? transport = null)
  {
    var endpoint = builder.Configuration[$"{Section}:Endpoint"];
    if (Uri.TryCreate(endpoint, UriKind.Absolute, out var store))
    {
      var label = builder.Configuration[$"{Section}:Label"] is { Length: > 0 } named ? named : LabelFilter.Null;
      IConfigurationRefresher? refresher = null;
      builder.Configuration.AddAzureAppConfiguration(options =>
      {
        if (transport is not null)
          options.ConfigureClientOptions(client => client.Transport = transport);
        options.Connect(store, credential())
          .Select("Hoss:*", label)
          .ConfigureRefresh(refresh =>
          {
            // Every Hoss:* setting, whether it is in the store yet or not (the table limits are usually not), for one
            // request; registering keys one by one costs a request each and never notices a key added later.
            refresh.RegisterAll();
            refresh.SetRefreshInterval(StoreRefresh);
          })
          .UseFeatureFlags(flags =>
          {
            flags.Select(KeyFilter.Any, label);
            flags.SetRefreshInterval(StoreRefresh);
          })
          .ConfigureStartupOptions(startup => startup.Timeout = TimeSpan.FromSeconds(15));
        refresher = options.GetRefresher();
      }, optional: true);   // unreachable: start on the defaults; the refresh tries again
      if (refresher is not null)
        builder.Services.AddSingleton(refresher);
    }

    builder.Services.AddFeatureManagement();
    builder.Services.AddHostedService<FeatureFlagsRefresh>();
    return builder;
  }

  /// <summary>The app's user-assigned managed identity in Azure (AZURE_CLIENT_ID); a developer's own sign-in locally.</summary>
  public static TokenCredential Credential(string? clientId) =>
    string.IsNullOrEmpty(clientId)
      ? new DefaultAzureCredential()
      : new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId));

  /// <summary>
  /// Every flag of <see cref="HossFeatures"/>: as configured where it is defined, else its default (a shipped feature
  /// stays on when the store is empty or unreachable).
  /// </summary>
  public static async Task<Dictionary<string, bool>> ReadAsync(IFeatureManager features, IFeatureDefinitionProvider definitions)
  {
    var read = new Dictionary<string, bool>();
    foreach (var (name, fallback) in HossFeatures.Defaults)
      read[name] = await definitions.GetFeatureDefinitionAsync(name) is null ? fallback : await features.IsEnabledAsync(name);
    return read;
  }
}

/// <summary>
/// Keeps the process's <see cref="FeatureFlags"/> up to date: read once before the host serves anything, then every
/// <see cref="Poll"/> (asking the store first, which goes to the network only once <see cref="FeatureFlagsSetup.StoreRefresh"/>
/// has passed). A page sees a change through <see cref="FeatureFlags.Changed"/>, without a reload.
/// </summary>
public sealed class FeatureFlagsRefresh(FeatureFlags flags, IFeatureManager features, IFeatureDefinitionProvider definitions,
  IEnumerable<IConfigurationRefresher> refreshers, TimeProvider clock, ILogger<FeatureFlagsRefresh> log) : BackgroundService
{
  public static readonly TimeSpan Poll = TimeSpan.FromSeconds(30);

  public override async Task StartAsync(CancellationToken cancellationToken)
  {
    await ReadAsync();
    await base.StartAsync(cancellationToken);
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    using var timer = new PeriodicTimer(Poll, clock);
    while (await timer.WaitForNextTickAsync(stoppingToken))
    {
      foreach (var refresher in refreshers)
        await refresher.TryRefreshAsync(stoppingToken);   // never throws: a failure keeps what was loaded
      await ReadAsync();
    }
  }

  private async Task ReadAsync()
  {
    try
    {
      flags.Set(await FeatureFlagsSetup.ReadAsync(features, definitions));
    }
    catch (Exception e)
    {
      // A malformed flag: keep the flags as they were.
      log.LogWarning(e, "Feature flags could not be read; keeping the previous values");
    }
  }
}
