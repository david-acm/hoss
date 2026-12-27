using System.Text.Json;
using Hoss.Features.GetFeatures;
using Hoss.Features.Usage;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The usage events a visit reports (docs/telemetry.md#usage-events), with no page drawn: a name from the fixed list and
/// the visit's random id, some of them once a visit, and never a failure the page would see.
/// </summary>
public sealed class VisitUsageShould
{
  private readonly FakeApi _api = new();
  private readonly VisitClient _client;
  private readonly VisitUsage _usage;

  public VisitUsageShould()
  {
    _client = new VisitClient(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });
    _usage = new VisitUsage(_client);
  }

  [Fact]
  public async Task Report_an_event_with_the_visit()
  {
    await _usage.SendUsageAsync(UsageEvent.LearnStarted);

    _api.BodyOf<SendUsage>(HttpMethod.Post, SendUsage.Route).Should().Be(new SendUsage(_client.VisitId, UsageEvent.LearnStarted));
    _api.Requests.Single().Body.Should().Contain("\"LearnStarted\"", "the event goes on the wire by name");
  }

  [Fact]
  public async Task Send_only_the_visit_the_event_and_the_flag()
  {
    await _usage.SendUsageAsync(UsageEvent.CoachBidding);

    JsonDocument.Parse(_api.Requests.Single().Body!).RootElement.EnumerateObject().Select(p => p.Name)
      .Should().BeEquivalentTo("visitId", "event", "flag");
  }

  [Fact]
  public async Task Not_let_a_failed_report_reach_the_page()
  {
    _api.Unreachable(HttpMethod.Post, SendUsage.Route);
    (await _usage.SendUsageAsync(UsageEvent.LearnSkipped)).Should().BeFalse();

    _api.TimesOut(HttpMethod.Post, SendUsage.Route);
    (await _usage.SendUsageAsync(UsageEvent.LearnSkipped)).Should().BeFalse();
  }

  [Fact]
  public async Task Report_an_event_meant_for_once_a_visit_only_once()
  {
    await _usage.SendUsageOnceAsync(UsageEvent.AppVisit);
    await _usage.SendUsageOnceAsync(UsageEvent.AppVisit);
    await _usage.SendUsageOnceAsync(UsageEvent.LastWayBots);

    _api.Usage.Should().Equal(("AppVisit", null), ("LastWayBots", null));
  }

  [Fact]
  public async Task Report_each_flag_once_a_visit_as_it_was_seen()
  {
    var flags = new Dictionary<string, bool> { [HossFeatures.LearnMode] = true, [HossFeatures.HardBot] = false };

    await _usage.SeeFlagsAsync(flags);
    await _usage.SeeFlagsAsync(flags);

    _api.Usage.Should().BeEquivalentTo(
      [("FlagOn", HossFeatures.LearnMode), ("FlagOff", HossFeatures.HardBot)], o => o.WithStrictOrdering());
  }

  [Fact]
  public async Task Report_a_flag_again_when_it_is_switched_during_the_visit()
  {
    await _usage.SeeFlagsAsync(new Dictionary<string, bool> { [HossFeatures.BidHint] = false });

    await _usage.SeeFlagsAsync(new Dictionary<string, bool> { [HossFeatures.BidHint] = true });

    _api.Usage.Should().Equal(("FlagOff", HossFeatures.BidHint), ("FlagOn", HossFeatures.BidHint));
  }

  [Fact]
  public void Remember_the_first_page_of_the_visit_query_aside()
  {
    _usage.ArrivedAt("games/123456").Should().BeFalse("no page has opened yet");

    _usage.Arrive("games/123456?playerId=1");
    _usage.Arrive("games/654321");

    _usage.ArrivedAt("/games/123456").Should().BeTrue();
    _usage.ArrivedAt("games/654321").Should().BeFalse("it was not the first");
  }
}
