using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.SubmitFeedback;
using Hoss.Features.Usage;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The per-visit id (docs/telemetry.md): a random id made when the page loads (or the app starts), sent with every call,
/// stored with feedback and carried by the usage events. Nothing about the player goes into it.
/// </summary>
public sealed class VisitShould
{
  private readonly FakeApi _api = new();

  private GameSession NewSession() => new(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") });

  [Fact]
  public async Task Send_the_same_random_visit_id_with_every_call()
  {
    var session = NewSession();

    await session.CreateGameAsync();
    await session.ReadFeaturesAsync();

    _api.Visits.Should().HaveCount(2).And.OnlyContain(v => v == session.VisitId.ToString());
    session.VisitId.Should().NotBe(Guid.Empty);
  }

  [Fact]
  public void Make_a_new_id_for_each_visit() =>
    NewSession().VisitId.Should().NotBe(NewSession().VisitId);

  [Fact]
  public async Task Send_feedback_with_the_visit_it_came_from()
  {
    var session = NewSession();

    await session.SendFeedbackAsync(new SubmitFeedback("Hi", FeedbackCategory.Idea));

    _api.BodyOf<SubmitFeedback>(HttpMethod.Post, "/api/feedback")!.VisitId.Should().Be(session.VisitId);
  }

  [Fact]
  public async Task Report_a_usage_event_with_the_visit()
  {
    var session = NewSession();

    await session.SendUsageAsync(UsageEvent.LearnStarted);

    var body = _api.BodyOf<SendUsage>(HttpMethod.Post, SendUsage.Route)!;
    body.Should().Be(new SendUsage(session.VisitId, UsageEvent.LearnStarted));
    _api.Requests.Single().Body.Should().Contain("\"LearnStarted\"", "the event goes on the wire by name");
  }

  [Fact]
  public async Task Not_let_a_failed_usage_report_reach_the_page()
  {
    _api.Unreachable(HttpMethod.Post, SendUsage.Route);

    var sent = await NewSession().SendUsageAsync(UsageEvent.LearnSkipped);

    sent.Should().BeFalse();
  }

  [Fact]
  public async Task Report_each_flag_once_a_visit_as_it_was_seen()
  {
    var session = NewSession();
    var flags = new Dictionary<string, bool> { [HossFeatures.LearnMode] = true, [HossFeatures.HardBot] = false };

    await session.SeeFlagsAsync(flags);
    await session.SeeFlagsAsync(flags);

    _api.Usage.Should().BeEquivalentTo(
      [("FlagOn", HossFeatures.LearnMode), ("FlagOff", HossFeatures.HardBot)], o => o.WithStrictOrdering());
  }

  [Fact]
  public async Task Report_a_flag_again_when_it_is_switched_during_the_visit()
  {
    var session = NewSession();
    await session.SeeFlagsAsync(new Dictionary<string, bool> { [HossFeatures.BidHint] = false });

    await session.SeeFlagsAsync(new Dictionary<string, bool> { [HossFeatures.BidHint] = true });

    _api.Usage.Should().Equal(("FlagOff", HossFeatures.BidHint), ("FlagOn", HossFeatures.BidHint));
  }

  [Fact]
  public async Task Send_only_the_visit_the_event_and_the_flag()
  {
    await NewSession().SendUsageAsync(UsageEvent.CoachBidding);

    JsonDocument.Parse(_api.Requests.Single().Body!).RootElement.EnumerateObject().Select(p => p.Name)
      .Should().BeEquivalentTo("visitId", "event", "flag");
  }
}
