using System.Diagnostics.Metrics;
using Hoss.Domain;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Telemetry;
using Microsoft.Extensions.Logging.Abstractions;
using Wolverine;
using static Hoss.Tests.BotTable;
using static Hoss.Tests.Lobby;

namespace Hoss.Tests.Telemetry;

/// <summary>
/// The load test's bot signals (docs/telemetry.md#bot-lateness-and-queue-wait): <c>hoss.bot.queue_wait</c> and
/// <c>hoss.bot.lateness</c>, in ms, with fixed low-cardinality tags only.
/// </summary>
public class BotMetricsShould
{
  private static readonly string[] LatenessTags = ["bot_level", "stage", "stale"];
  private static readonly DateTimeOffset Start = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

  [Fact]
  public void Record_how_long_a_message_waited_in_its_queue_since_it_was_sent()
  {
    var clock = new StoppedClock(Start);
    using var metrics = new BotMetrics(clock);
    using var capture = new Capture(metrics.Meter);

    clock.Advance(TimeSpan.FromMilliseconds(750));
    metrics.QueueWaited(BotMetrics.GameChangedMessage, Start);

    var wait = capture.Single(BotMetrics.QueueWaitName);
    wait.Value.Should().Be(750);
    wait.Unit.Should().Be("ms");
    wait.Tags.Should().Equal(new Dictionary<string, object?> { ["message"] = "game_changed" });
  }

  [Fact]
  public void Record_how_late_a_bot_turn_started_by_bot_level_and_stage()
  {
    var clock = new StoppedClock(Start);
    using var metrics = new BotMetrics(clock);
    using var capture = new Capture(metrics.Meter);
    var game = Given(AnnAndThreeBots);

    clock.Advance(TimeSpan.FromMilliseconds(1300));
    metrics.TurnStarted(Start + TimeSpan.FromMilliseconds(1200), game, new Seat(1), stale: false);

    var late = capture.Single(BotMetrics.LatenessName);
    late.Value.Should().Be(100);
    late.Unit.Should().Be("ms");
    late.Tags.Should().Equal(new Dictionary<string, object?> { ["bot_level"] = "easy", ["stage"] = "deal", ["stale"] = "false" });
  }

  [Theory]
  [InlineData(GameStage.ReadyToDeal, "deal")]
  [InlineData(GameStage.Bidding, "bidding")]
  [InlineData(GameStage.SelectingTrump, "trump")]
  [InlineData(GameStage.Exchanging, "hoss_swap")]
  [InlineData(GameStage.Playing, "play")]
  [InlineData(GameStage.Finished, "other")]
  public void Tag_the_stage_the_turn_found_the_game_in(GameStage stage, string tag)
  {
    using var metrics = new BotMetrics(new StoppedClock(Start));
    using var capture = new Capture(metrics.Meter);

    metrics.TurnStarted(Start, Given(AnnAndThreeBots) with { Stage = stage }, new Seat(1), stale: false);

    capture.Single(BotMetrics.LatenessName).Tags["stage"].Should().Be(tag);
  }

  [Theory]
  [InlineData(0, "easy")]
  [InlineData(1, "medium")]
  [InlineData(2, "hard")]
  public void Tag_the_bots_level(int seat, string tag)
  {
    using var metrics = new BotMetrics(new StoppedClock(Start));
    using var capture = new Capture(metrics.Meter);

    metrics.TurnStarted(Start, Given(FourBots(BotLevel.Easy, BotLevel.Medium, BotLevel.Hard, BotLevel.Easy)), new Seat(seat), stale: false);

    capture.Single(BotMetrics.LatenessName).Tags["bot_level"].Should().Be(tag);
  }

  [Fact]
  public void Tag_a_seat_a_person_took_back_as_no_bot()
  {
    using var metrics = new BotMetrics(new StoppedClock(Start));
    using var capture = new Capture(metrics.Meter);

    metrics.TurnStarted(Start, Given(AnnAndThreeBots), new Seat(0), stale: true);

    capture.Single(BotMetrics.LatenessName).Tags["bot_level"].Should().Be("none");
  }

  [Fact]
  public void Record_no_queue_wait_for_an_envelope_without_a_send_time()
  {
    using var metrics = new BotMetrics(new StoppedClock(Start));
    using var capture = new Capture(metrics.Meter);

    metrics.QueueWaited(BotMetrics.BotTurnMessage, default);

    capture.Recorded.Should().BeEmpty();
  }

  [Fact]
  public void Record_no_lateness_for_a_turn_sent_without_a_due_time()
  {
    using var metrics = new BotMetrics(new StoppedClock(Start));
    using var capture = new Capture(metrics.Meter);

    metrics.TurnStarted(null, Given(AnnAndThreeBots), new Seat(1), stale: false);

    capture.Recorded.Should().BeEmpty("a recovered turn (BotRecovery) has no GameChanged to be late against");
  }

  [Fact]
  public void Never_record_a_negative_time()
  {
    using var metrics = new BotMetrics(new StoppedClock(Start));
    using var capture = new Capture(metrics.Meter);

    metrics.QueueWaited(BotMetrics.BotTurnMessage, Start + TimeSpan.FromSeconds(1));
    metrics.TurnStarted(Start + TimeSpan.FromSeconds(1), Given(AnnAndThreeBots), new Seat(1), stale: false);

    capture.Recorded.Should().HaveCount(2);
    capture.Recorded.Should().AllSatisfy(m => m.Value.Should().BeApproximately(0, 0.001, "a time is clamped at 0"));
  }

  [Fact]
  public void Time_a_bot_turn_from_its_envelope_and_its_due_time_when_the_handler_plays_it()
  {
    var clock = new StoppedClock(Start);
    using var metrics = new BotMetrics(clock);
    using var capture = new Capture(metrics.Meter);
    var game = Given(AnnAndThreeBots);
    var turn = BotTurn.Due(game)! with { DueAt = Start + TimeSpan.FromMilliseconds(1400) };
    var envelope = new Envelope(turn) { SentAt = Start + TimeSpan.FromMilliseconds(1500) };

    clock.Advance(TimeSpan.FromMilliseconds(1600));
    var (events, _) = Handle(turn, game, metrics, envelope);

    events.Should().NotBeEmpty("the bot in seat 1 deals");
    capture.Single(BotMetrics.QueueWaitName).Value.Should().Be(100);
    capture.Single(BotMetrics.QueueWaitName).Tags["message"].Should().Be("bot_turn");
    var late = capture.Single(BotMetrics.LatenessName);
    late.Value.Should().Be(200);
    late.Tags["stale"].Should().Be("false");
  }

  [Fact]
  public void Time_a_turn_the_stream_moved_past_as_stale()
  {
    var clock = new StoppedClock(Start);
    using var metrics = new BotMetrics(clock);
    using var capture = new Capture(metrics.Meter);
    var game = Given(AnnAndThreeBots);
    var turn = new BotTurn(game.GameId.Value, new Seat(1), game.Version - 1) { DueAt = Start };

    clock.Advance(TimeSpan.FromMilliseconds(40));
    var (events, _) = Handle(turn, game, metrics, new Envelope(turn) { SentAt = Start });

    events.Should().BeEmpty();
    capture.Single(BotMetrics.LatenessName).Tags.Should().Equal(
      new Dictionary<string, object?> { ["bot_level"] = "easy", ["stage"] = "deal", ["stale"] = "true" });
  }

  [Fact]
  public void Tag_nothing_that_names_a_game_a_seat_or_a_player()
  {
    var clock = new StoppedClock(Start);
    using var metrics = new BotMetrics(clock);
    using var capture = new Capture(metrics.Meter);
    var game = Given(AnnAndThreeBots);
    var turn = BotTurn.Due(game)! with { DueAt = Start };

    Handle(turn, game, metrics, new Envelope(turn) { SentAt = Start });

    capture.Recorded.Should().NotBeEmpty();
    capture.Recorded.Where(m => m.Name == BotMetrics.LatenessName).Should().OnlyContain(m => m.Tags.Keys.All(LatenessTags.Contains));
    capture.Recorded.Where(m => m.Name == BotMetrics.QueueWaitName).Should().OnlyContain(m => m.Tags.Keys.SequenceEqual(new[] { "message" }));
  }

  private static (Wolverine.Polecat.Events, Hoss.Features.GameChanged?) Handle(BotTurn turn, HossGame game, BotMetrics metrics, Envelope envelope)
  {
    using var turns = new TurnMetrics(TimeProvider.System);
    using var answerTime = Table.AnswerTime();
    return BotTurnHandler.Handle(turn, game, new Shuffler(new Random(42)), turns, metrics, answerTime, envelope, NullLogger<BotTurn>.Instance);
  }

  internal sealed record Captured(string Name, double Value, string? Unit, Dictionary<string, object?> Tags);

  /// <summary>Listens to one meter instance only, so other tests' instruments of the same name never leak in.</summary>
  internal sealed class Capture : IDisposable
  {
    private readonly MeterListener _listener = new();

    public Capture(Meter meter)
    {
      _listener.InstrumentPublished = (instrument, listener) =>
      {
        if (ReferenceEquals(instrument.Meter, meter))
          listener.EnableMeasurementEvents(instrument);
      };
      _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Add(instrument, value, tags));
      _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Add(instrument, value, tags));
      _listener.Start();
    }

    public List<Captured> Recorded { get; } = [];

    public Captured Single(string name) => Recorded.Should().ContainSingle(m => m.Name == name).Subject;

    /// <summary>Reads the meter's observable instruments (the gauges) now.</summary>
    public void Observe() => _listener.RecordObservableInstruments();

    private void Add(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
      var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
      foreach (var tag in tags)
        dict[tag.Key] = tag.Value;
      lock (Recorded)
        Recorded.Add(new Captured(instrument.Name, value, instrument.Unit, dict));
    }

    public void Dispose() => _listener.Dispose();
  }

  internal sealed class StoppedClock(DateTimeOffset now) : TimeProvider
  {
    private DateTimeOffset _now = now;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
  }
}
