using System.Net;
using System.Text.Json;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Layout;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The iOS app's flags (docs/feature-flags.md): read from <c>GET /api/features</c> when the app opens and when it comes
/// back to the foreground, kept on the device (<c>hoss-features</c>) so an app opened offline uses what it saw last, or
/// the defaults. On the web the server keeps the flags and the keeper reads and stores nothing.
/// </summary>
public sealed class FeatureFlagsKeeperShould : UiTest
{
  private const string Path = "/api/features";

  private FeatureFetch InTheApp()
  {
    var fetch = new FeatureFetch(fromApi: true);
    Services.AddSingleton(fetch);
    return fetch;
  }

  private void Stored(string? json) =>
    JSInterop.Setup<string?>("localStorage.getItem", FeatureMemory.StorageKey).SetResult(json);

  private IEnumerable<string?> Writes() =>
    JSInterop.Invocations.Where(i => i.Identifier == "localStorage.setItem" && (string?)i.Arguments[0] == FeatureMemory.StorageKey)
      .Select(i => i.Arguments[1] as string);

  private int Reads() => Api.Requests.Count(r => r.Method == HttpMethod.Get && r.PathAndQuery == Path);

  [Fact]
  public void ReadNothingOnTheWebWhereTheServerKeepsTheFlags()
  {
    Stored(null);

    Render<FeatureFlagsKeeper>();

    Reads().Should().Be(0);
    JSInterop.Invocations.Should().NotContain(i => i.Arguments.Contains(FeatureMemory.StorageKey));
    Flags.All.Should().Equal(HossFeatures.Defaults);
  }

  [Fact]
  public void UseTheServersFlagsWhenTheAppOpens()
  {
    InTheApp();
    Stored(null);
    Api.Reply(HttpMethod.Get, Path, new Dictionary<string, bool> { [HossFeatures.Music] = false, [HossFeatures.HardBot] = true });

    var cut = Render<FeatureFlagsKeeper>();

    cut.WaitForAssertion(() => Flags.IsOn(HossFeatures.Music).Should().BeFalse());
    Flags.IsOn(HossFeatures.HardBot).Should().BeTrue();
  }

  [Fact]
  public void KeepTheServersFlagsOnTheDevice()
  {
    InTheApp();
    Stored(null);
    Api.Reply(HttpMethod.Get, Path, new Dictionary<string, bool> { [HossFeatures.Music] = false });

    var cut = Render<FeatureFlagsKeeper>();

    cut.WaitForAssertion(() => Writes().Should().ContainSingle());
    JsonSerializer.Deserialize<Dictionary<string, bool>>(Writes().Single()!)!
      .Should().Contain(HossFeatures.Music, false).And.ContainKey(HossFeatures.Christmas);
  }

  [Fact]
  public void UseTheFlagsItSawLastWhenTheServerCantBeReached()
  {
    InTheApp();
    Stored("""{"Christmas":false,"HardBot":true}""");
    Api.Unreachable(HttpMethod.Get, Path);

    var cut = Render<FeatureFlagsKeeper>();

    cut.WaitForAssertion(() => Flags.IsOn(HossFeatures.Christmas).Should().BeFalse());
    Flags.IsOn(HossFeatures.HardBot).Should().BeTrue();
    Writes().Should().BeEmpty("no answer, nothing new to keep");
  }

  [Fact]
  public void UseTheDefaultsWhenOfflineWithNothingStored()
  {
    InTheApp();
    Stored("not json");
    Api.Reply(HttpMethod.Get, Path, HttpStatusCode.ServiceUnavailable);

    var cut = Render<FeatureFlagsKeeper>();

    cut.WaitForAssertion(() => Reads().Should().Be(1));
    Flags.All.Should().Equal(HossFeatures.Defaults);
  }

  [Fact]
  public void ReadTheFlagsAgainWhenTheAppComesBackToTheForeground()
  {
    var fetch = InTheApp();
    Stored(null);
    Api.Reply(HttpMethod.Get, Path, new Dictionary<string, bool>());
    var cut = Render<FeatureFlagsKeeper>();
    cut.WaitForAssertion(() => Reads().Should().Be(1));

    Api.Reply(HttpMethod.Get, Path, new Dictionary<string, bool> { [HossFeatures.ThemeSounds] = false });
    fetch.Request();

    cut.WaitForAssertion(() => Reads().Should().Be(2));
    cut.WaitForAssertion(() => Flags.IsOn(HossFeatures.ThemeSounds).Should().BeFalse());
  }

  // ---- Which flags this visit saw (usage events, docs/telemetry.md) ----

  [Fact]
  public void ReportEveryFlagThisVisitSeesOnTheWeb()
  {
    Stored(null);
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.LearnMode] = true });

    var cut = Render<FeatureFlagsKeeper>();

    cut.WaitForAssertion(() => Api.Usage.Should().HaveCount(HossFeatures.Defaults.Count));
    Api.Usage.Should().Contain(("FlagOn", HossFeatures.LearnMode)).And.Contain(("FlagOff", HossFeatures.HardBot))
      .And.Contain(("FlagOn", HossFeatures.Music));
  }

  [Fact]
  public void ReportTheFlagsTheAppReadFromTheServer()
  {
    InTheApp();
    Stored(null);
    Api.Reply(HttpMethod.Get, Path, new Dictionary<string, bool> { [HossFeatures.HardBot] = true });

    var cut = Render<FeatureFlagsKeeper>();

    cut.WaitForAssertion(() => Api.Usage.Should().Contain(("FlagOn", HossFeatures.HardBot)));
    Api.Usage.Should().NotContain(("FlagOff", HossFeatures.HardBot), "the app reports what it uses once the server answered");
  }

  [Fact]
  public void SitInTheLayoutOfEveryPage()
  {
    var layout = File.ReadAllText(System.IO.Path.Combine(Repository.Root(), "src", "Hoss.Ui", "Layout", "MainLayout.razor"));

    layout.Should().Contain("<FeatureFlagsKeeper />");
  }
}
