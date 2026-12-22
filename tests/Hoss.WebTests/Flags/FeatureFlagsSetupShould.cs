using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Azure.Core;
using Azure.Core.Pipeline;
using Hoss.Features.GetFeatures;
using Hoss.Tables;
using Hoss.Web;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;
using Microsoft.Extensions.Configuration.AzureAppConfiguration.Extensions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Hoss.WebTests.Flags;

/// <summary>
/// Where the host's flags come from (docs/feature-flags.md): the App Configuration store when an endpoint is set, read
/// with the app's identity; without one, or when the store can't be reached, the app starts on the configuration's
/// <c>FeatureManagement</c> section and the defaults. No test reaches Azure: the store's address goes nowhere and the
/// credential refuses at once, or a <see cref="FakeStore"/> in memory answers.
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

  /// <summary>
  /// The table limits (docs/table-limits.md) are not in the store until the owner needs them: one added, changed or deleted
  /// while the app runs has to arrive all the same, without a restart.
  /// </summary>
  [Fact]
  public async Task Bring_a_setting_added_to_the_store_later_to_the_running_app()
  {
    var store = new FakeStore();
    var builder = Builder(("AppConfiguration:Endpoint", FakeStore.Address));
    builder.AddHossFeatureFlags(new AnyIdentity(), new HttpClientTransport(store));
    await using var app = builder.Build();
    var refresher = app.Services.GetRequiredService<IConfigurationRefresher>();
    TableLimits.Read(app.Configuration).Should().Be(TableLimits.None);

    store.Settings[TableLimits.BotsKey] = "8";
    (await RefreshAsync()).Bots.Should().Be(8);
    store.Settings[TableLimits.BotsKey] = "28";
    (await RefreshAsync()).Bots.Should().Be(28);
    store.Settings.Remove(TableLimits.BotsKey);
    (await RefreshAsync()).Should().Be(TableLimits.None);

    // The store says something changed, so the next refresh asks it at once instead of after StoreRefresh.
    async Task<TableLimits> RefreshAsync()
    {
      refresher.ProcessPushNotification(new PushNotification
      {
        ResourceUri = new Uri(FakeStore.Address), EventType = "Microsoft.AppConfiguration.KeyValueModified", SyncToken = "token=1;sn=1",
      }, TimeSpan.Zero);
      (await refresher.TryRefreshAsync()).Should().BeTrue();
      return TableLimits.Read(app.Configuration);
    }
  }

  /// <summary>An App Configuration store in memory, as much of its REST API as the provider reads: lists of settings, and one by its key, with ETags.</summary>
  private sealed class FakeStore : HttpMessageHandler
  {
    public const string Address = "https://store.test";

    public Dictionary<string, string> Settings { get; } = [];

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
      var path = request.RequestUri!.AbsolutePath;
      var single = path.StartsWith("/kv/", StringComparison.Ordinal) ? Uri.UnescapeDataString(path["/kv/".Length..]) : null;
      var filter = QueryHelpers.ParseQuery(request.RequestUri.Query)["key"].ToString().TrimEnd('*');
      var found = Settings.Where(s => single is null ? s.Key.StartsWith(filter, StringComparison.Ordinal) : s.Key == single).ToList();
      if (single is not null && found.Count == 0)
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("") });

      var etag = ETag(string.Join(';', found));
      var unchanged = request.Headers.TryGetValues("If-None-Match", out var known) && known.Contains(etag);
      var items = found.Select(s => new { etag = ETag($"{s}").Trim('"'), key = s.Key, label = (string?)null, content_type = "", value = s.Value,
        last_modified = "2026-12-22T00:00:00+00:00", locked = false, tags = new { } });
      var response = new HttpResponseMessage(unchanged ? HttpStatusCode.NotModified : HttpStatusCode.OK)
      {
        Content = new StringContent(unchanged ? "" : JsonSerializer.Serialize<object>(single is null ? new { items } : items.Single())),
      };
      response.Headers.TryAddWithoutValidation("ETag", etag);
      return Task.FromResult(response);
    }

    private static string ETag(string content) => $"\"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)))}\"";
  }

  private sealed class AnyIdentity : TokenCredential
  {
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
      new("token", DateTimeOffset.MaxValue);

    public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
      new(GetToken(requestContext, cancellationToken));
  }

  /// <summary>No identity to sign in with: the store can't be read, as on a machine outside Azure.</summary>
  private sealed class NoIdentity : TokenCredential
  {
    public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
      throw new InvalidOperationException("no identity here");

    public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
      throw new InvalidOperationException("no identity here");
  }
}
