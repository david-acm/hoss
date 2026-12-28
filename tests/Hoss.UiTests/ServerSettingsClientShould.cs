using System.Net;
using Hoss.Features.GetAppVersion;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// <see cref="ServerSettingsClient"/>, with no page drawn: the feature flags and the iOS app version thresholds come
/// back as the server answered, and as null when it can't be reached or answers anything else, never as an error. What the
/// app then does is <see cref="Layout.FeatureFlagsKeeperShould"/>'s and <see cref="Layout.AppVersionPromptShould"/>'s.
/// </summary>
public sealed class ServerSettingsClientShould
{
  private readonly FakeApi _api = new();
  private readonly FakeClock _clock = new();
  private readonly ServerSettingsClient _settings;

  public ServerSettingsClientShould() =>
    _settings = new(new VisitClient(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") }), _clock);

  [Fact]
  public async Task ReadTheFeatureFlags()
  {
    _api.Reply(HttpMethod.Get, HossFeatures.Route, new Dictionary<string, bool> { [HossFeatures.Music] = false, [HossFeatures.HardBot] = true });

    var flags = await _settings.ReadFeaturesAsync();

    flags.Should().BeEquivalentTo(new Dictionary<string, bool> { [HossFeatures.Music] = false, [HossFeatures.HardBot] = true });
    _api.Requests.Should().Equal((HttpMethod.Get, HossFeatures.Route, null));
  }

  [Fact]
  public async Task ReadTheAppVersionThresholds()
  {
    _api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));

    (await _settings.ReadAppVersionAsync()).Should().Be(new AppVersionPolicy("1.3.0", null));

    _api.Requests.Should().Equal((HttpMethod.Get, AppVersionPolicy.Route, null));
  }

  [Theory]
  [InlineData(HossFeatures.Route)]
  [InlineData(AppVersionPolicy.Route)]
  public async Task ReadNothingFromAServerThatIsAwayOrAnswersAnythingElse(string route)
  {
    _api.Unreachable(HttpMethod.Get, route);
    (await ReadAsync(route)).Should().BeNull("the network is down");

    _api.TimesOut(HttpMethod.Get, route);
    (await ReadAsync(route)).Should().BeNull("the network let it hang");

    _api.Reply(HttpMethod.Get, route, HttpStatusCode.ServiceUnavailable);
    (await ReadAsync(route)).Should().BeNull("the server turned it down");

    _api.Reply(HttpMethod.Get, route, "not what the app asked for");
    (await ReadAsync(route)).Should().BeNull("the answer is no settings");
  }

  [Fact]
  public async Task TakeAnAppVersionThatComesJustInTime()
  {
    _api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", null));
    var held = _api.HoldBeforeArrival(HttpMethod.Get, AppVersionPolicy.Route, nth: 1);
    var read = _settings.ReadAppVersionAsync();

    _clock.Advance(TimeSpan.FromSeconds(4.9));
    held.SetResult();

    (await read).Should().Be(new AppVersionPolicy("1.3.0", null));
  }

  /// <summary>An update prompt must not come up well into a game: a slow answer counts as none.</summary>
  [Fact]
  public async Task GiveUpOnTheAppVersionAfterFiveSeconds()
  {
    _api.Reply(HttpMethod.Get, AppVersionPolicy.Route, new AppVersionPolicy("1.3.0", "1.3.0"));
    _api.HoldBeforeArrival(HttpMethod.Get, AppVersionPolicy.Route, nth: 1);
    var read = _settings.ReadAppVersionAsync();

    _clock.Advance(TimeSpan.FromSeconds(4.9));
    read.IsCompleted.Should().BeFalse("the server still has time to answer");

    _clock.Advance(TimeSpan.FromSeconds(0.1));
    (await read.WaitAsync(TimeSpan.FromSeconds(10))).Should().BeNull();
  }

  private async Task<object?> ReadAsync(string route) =>
    route == HossFeatures.Route ? await _settings.ReadFeaturesAsync() : await _settings.ReadAppVersionAsync();
}
