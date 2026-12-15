using Azure.Core;
using Hoss.Features.GetFeatures;
using Hoss.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Hoss.WebTests.Flags;

/// <summary>
/// Where the host's flags come from (docs/feature-flags.md): the App Configuration store when an endpoint is set, read
/// with the app's identity; without one, or when the store can't be reached, the app starts on the configuration's
/// <c>FeatureManagement</c> section and the defaults. No test reaches Azure: the store's address goes nowhere and the
/// credential refuses at once.
/// </summary>
public sealed class FeatureFlagsSetupShould
{
  private static WebApplicationBuilder Builder(params (string Key, string Value)[] settings)
  {
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
    foreach (var (key, value) in settings)
      builder.Configuration[key] = value;
    builder.Services.AddSingleton(new FeatureFlags());   // as AddHoss registers them
    builder.Services.AddSingleton(TimeProvider.System);
    return builder;
  }

  private static Task<Dictionary<string, bool>> Read(WebApplication app) =>
    FeatureFlagsSetup.ReadAsync(app.Services.GetRequiredService<IFeatureManager>(),
      app.Services.GetRequiredService<IFeatureDefinitionProvider>());

  [Fact]
  public async Task Start_on_the_defaults_when_the_store_cannot_be_reached()
  {
    var builder = Builder(("AppConfiguration:Endpoint", "https://localhost:1"), ("AppConfiguration:Label", "dev"));

    builder.AddHossFeatureFlags(new NoIdentity());
    await using var app = builder.Build();

    (await Read(app)).Should().Equal(HossFeatures.Defaults);
  }

  [Fact]
  public async Task Keep_asking_a_store_it_could_not_reach_at_start()
  {
    var builder = Builder(("AppConfiguration:Endpoint", "https://localhost:1"));

    builder.AddHossFeatureFlags(new NoIdentity());
    await using var app = builder.Build();

    app.Services.GetServices<IConfigurationRefresher>().Should().ContainSingle();
  }

  [Fact]
  public async Task Use_the_configured_flags_over_the_defaults_when_the_store_cannot_be_reached()
  {
    var builder = Builder(("AppConfiguration:Endpoint", "https://localhost:1"), ("FeatureManagement:Music", "false"));

    builder.AddHossFeatureFlags(new NoIdentity());
    await using var app = builder.Build();

    (await Read(app))[HossFeatures.Music].Should().BeFalse();
  }

  [Fact]
  public async Task Ask_no_store_without_an_endpoint()
  {
    var builder = Builder();

    builder.AddHossFeatureFlags();
    await using var app = builder.Build();

    app.Services.GetServices<IConfigurationRefresher>().Should().BeEmpty();
    (await Read(app)).Should().Equal(HossFeatures.Defaults);
  }

  [Fact]
  public void Read_the_store_as_the_apps_own_identity_in_Azure() =>
    FeatureFlagsSetup.Credential("00000000-0000-0000-0000-000000000001").GetType().Name.Should().Be("ManagedIdentityCredential");

  [Fact]
  public void Read_the_store_as_the_developer_elsewhere() =>
    FeatureFlagsSetup.Credential(null).GetType().Name.Should().Be("DefaultAzureCredential");

  /// <summary>No identity to sign in with: the store can't be read, as on a machine outside Azure.</summary>
  private sealed class NoIdentity : TokenCredential
  {
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
      throw new InvalidOperationException("no identity here");

    public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
      throw new InvalidOperationException("no identity here");
  }
}
