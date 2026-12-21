using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Hoss.Domain;
using Hoss.Telemetry;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;

namespace Hoss.WebTests.Telemetry;

/// <summary>
/// Per-turn think-time telemetry (docs/telemetry.md): <c>hoss.turn.duration</c> on <c>Meter("Hoss.Gameplay")</c>,
/// emitted for human and bot turns across all four stages without any PII.
/// </summary>
public class TurnDurationShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private static readonly string[] AllowedTags = ["actor", "stage", "bot_level", "trick_number", "is_lead", "forced"];

  [Fact]
  public void Register_the_gameplay_meter_when_a_connection_string_is_set()
  {
    var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
      [Hoss.Web.Telemetry.ConnectionStringKey] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://127.0.0.1:9/",
    }).Build();

    using var provider = new ServiceCollection().AddLogging().AddHossTelemetry(configuration).BuildServiceProvider();
    provider.GetRequiredService<MeterProvider>().Should().NotBeNull();

    using var meter = new Meter("Hoss.Gameplay");
    var histogram = meter.CreateHistogram<double>("hoss.turn.duration", "ms");
    histogram.Enabled.Should().BeTrue("AddHossTelemetry must subscribe the MeterProvider to Meter(\"Hoss.Gameplay\")");
  }

  [Fact]
  public void Keep_the_subtracted_trick_animation_in_step_with_the_default_themes_taken_trick() =>
    TurnMetrics.TakenTrickAnimation.Should().Be(CardMotion.For(HossThemes.Default.Palette).TakenTrick,
      "human trick-lead durations subtract the paced Wood TakenTrick, so a pacing change must update the constant too");

  [Fact]
  public async Task Record_human_turns_across_bidding_trump_hoss_swap_and_play_without_pii()
  {
    using var captured = new TurnHistogram();

    var (gameId, ann, _, cid, dee) = await Host.CidHossesHeartsAsync();
    var beforeAsk = (await SnapshotOf(gameId))!;
    await Host.AskPartnerCardAsync(gameId, cid.PlayerId, PartnerCardRequest.BestCard, discard: beforeAsk.Hands[new Seat(cid.Seat)][0]);

    var beforeGive = (await SnapshotOf(gameId))!;
    await Host.GivePartnerCardAsync(gameId, ann.PlayerId, beforeGive.Hands[new Seat(ann.Seat)][0]);

    // Play the opening lead (trick 1, is_lead = true) and the next follow (trick 1, is_lead = false).
    var beforeLead = (await SnapshotOf(gameId))!;
    await Host.PlayCardAsync(gameId, cid.PlayerId, beforeLead.Hands[new Seat(cid.Seat)][0]);

    var beforeFollow = (await SnapshotOf(gameId))!;
    var followCard = beforeFollow.CurrentTrick!.LegalPlays(beforeFollow.Hands[new Seat(dee.Seat)])[0];
    await Host.PlayCardAsync(gameId, dee.PlayerId, followCard);

    var recorded = captured.Recorded.ToArray();
    recorded.Should().HaveCountGreaterThanOrEqualTo(7, "bidding (2), trump (1), hoss_swap (2), and play (2) turns should all emit");
    recorded.Should().OnlyContain(m => m.Unit == "ms" && m.Value >= 0);
    recorded.Should().OnlyContain(m => m.Tags.Keys.All(k => AllowedTags.Contains(k)),
      "hoss.turn.duration must carry only fixed low-cardinality tags and zero PII");

    recorded.Should().Contain(m => m.Tag("actor") == "human" && m.Tag("stage") == "bidding" && m.Tag("bot_level") == "none");
    recorded.Should().Contain(m => m.Tag("actor") == "human" && m.Tag("stage") == "trump" && m.Tag("bot_level") == "none");
    recorded.Count(m => m.Tag("actor") == "human" && m.Tag("stage") == "hoss_swap" && m.Tag("bot_level") == "none")
      .Should().Be(2);
    recorded.Should().Contain(m =>
      m.Tag("actor") == "human" && m.Tag("stage") == "play" && m.Tag("bot_level") == "none"
      && m.Tag("trick_number") == "1" && m.Tag("is_lead") == "true" && m.Tag("forced") == "false");
    recorded.Should().Contain(m =>
      m.Tag("actor") == "human" && m.Tag("stage") == "play" && m.Tag("bot_level") == "none"
      && m.Tag("trick_number") == "1" && m.Tag("is_lead") == "false");
  }

  [Fact]
  public async Task Record_bot_turns_with_bot_actor_and_level()
  {
    using var captured = new TurnHistogram();

    var (gameId, ann, bob, cid, _) = await Host.ReadyTableAsync();
    await Host.LeaveAsync(gameId, cid.PlayerId);
    await Host.ReplaceWithBotAsync(gameId, ann.PlayerId, cid.Seat, BotLevel.Medium);

    // Bob deals; Cid (now a Medium bot, seat 2) bids first automatically via BotTurnHandler.
    await Host.DealAsync(gameId, bob.PlayerId);

    captured.Recorded.Should().Contain(m =>
      m.Tag("actor") == "bot" && m.Tag("stage") == "bidding" && m.Tag("bot_level") == "medium" && m.Value >= 0);
  }

  private sealed record Measurement(double Value, string? Unit, IReadOnlyDictionary<string, string?> Tags)
  {
    public string? Tag(string key) => Tags.TryGetValue(key, out var value) ? value : null;
  }

  private sealed class TurnHistogram : IDisposable
  {
    private readonly MeterListener _listener = new();

    public TurnHistogram()
    {
      _listener.InstrumentPublished = (instrument, listener) =>
      {
        if (instrument.Meter.Name == "Hoss.Gameplay" && instrument.Name == "hoss.turn.duration")
          listener.EnableMeasurementEvents(instrument);
      };
      _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
      {
        var dict = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var tag in tags)
          dict[tag.Key] = tag.Value?.ToString();
        Recorded.Add(new Measurement(value, instrument.Unit, dict));
      });
      _listener.Start();
    }

    public ConcurrentBag<Measurement> Recorded { get; } = [];

    public void Dispose() => _listener.Dispose();
  }
}
