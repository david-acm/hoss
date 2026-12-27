using System.Diagnostics.Metrics;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.Bots;
using Hoss.Features.DealHand;
using Hoss.Features.GivePartnerCard;
using Hoss.Features.LeaveGame;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.ReplaceWithBot;
using Hoss.Features.ReturnToSeat;
using Hoss.Features.SelectTrump;
using Hoss.Telemetry;
using Microsoft.Extensions.Logging.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Telemetry;

public class TurnMetricsShould
{
  private static readonly string[] AllowedTags = ["actor", "stage", "bot_level", "trick_number", "is_lead", "forced"];

  [Fact]
  public void Record_human_turns_across_all_four_stages_with_exact_elapsed_ms_and_zero_pii()
  {
    var clock = new StoppedClock();
    using var metrics = new TurnMetrics(clock);
    using var listener = new Capture(metrics);

    var game = ReadyTable(100001);
    var dealt = Deal(game);
    metrics.Record(game, dealt);
    game = HossGame.Fold(game, dealt);
    listener.Recorded.Should().BeEmpty("dealing starts the clock but is not a turn");

    // Bidding: Cid calls Hoss after 2400 ms, then the others are asked: Dee passes after 700 ms, Bob 1100 ms later.
    clock.Advance(TimeSpan.FromMilliseconds(2400));
    var cidId = game.Players.Single(p => p.Seat == new Seat(2)).Id;
    var cidBid = PlaceBidDecider.Decide(new PlaceBid(cidId, Bid.Hoss), game);
    metrics.Record(game, cidBid);
    game = HossGame.Fold(game, cidBid);

    clock.Advance(TimeSpan.FromMilliseconds(700));
    var deeId = game.Players.Single(p => p.Seat == new Seat(3)).Id;
    var deeBid = PlaceBidDecider.Decide(new PlaceBid(deeId, Bid.Pass), game);
    metrics.Record(game, deeBid);
    game = HossGame.Fold(game, deeBid);

    var annsPass = PlaceBidDecider.Decide(new PlaceBid(new PlayerId(1), Bid.Pass), game);   // her partner's Hoss: she passes untimed here
    game = HossGame.Fold(game, annsPass);

    clock.Advance(TimeSpan.FromMilliseconds(1100));
    var bobId = game.Players.Single(p => p.Seat == new Seat(1)).Id;
    var bobBid = PlaceBidDecider.Decide(new PlaceBid(bobId, Bid.Pass), game);
    metrics.Record(game, bobBid);
    game = HossGame.Fold(game, bobBid);

    // Trump: Cid selects Hearts after 3100 ms.
    clock.Advance(TimeSpan.FromMilliseconds(3100));
    var trump = SelectTrumpDecider.Decide(new SelectTrump(cidId, Suit.Hearts), game);
    metrics.Record(game, trump);
    game = HossGame.Fold(game, trump);

    // Hoss swap: Cid asks and discards after 1900 ms; Ann gives after 1500 ms.
    clock.Advance(TimeSpan.FromMilliseconds(1900));
    var ask = AskPartnerCardDecider.Decide(new AskPartnerCard(cidId, PartnerCardRequest.BestCard, null, game.Hands[new Seat(2)][0]), game);
    metrics.Record(game, ask);
    game = HossGame.Fold(game, ask);

    clock.Advance(TimeSpan.FromMilliseconds(1500));
    var annId = game.Players.Single(p => p.Seat == new Seat(0)).Id;
    var give = GivePartnerCardDecider.Decide(new GivePartnerCard(annId, game.Hands[new Seat(0)][0]), game);
    metrics.Record(game, give);
    game = HossGame.Fold(game, give);

    // Play trick 1 lead (no TakenTrick deduction on trick 1): Cid leads after 1250 ms.
    clock.Advance(TimeSpan.FromMilliseconds(1250));
    var lead = PlayCardDecider.Decide(new PlayCard(cidId, game.Hands[new Seat(2)][0]), game);
    metrics.Record(game, lead);
    game = HossGame.Fold(game, lead);

    // Play trick 1 follow: Dee follows after 800 ms.
    clock.Advance(TimeSpan.FromMilliseconds(800));
    var deeSeat = game.CurrentSeat!.Value;
    deeSeat.Should().Be(new Seat(3));
    var deeLegal = game.CurrentTrick!.LegalPlays(game.Hands[deeSeat]);
    var follow = PlayCardDecider.Decide(new PlayCard(deeId, deeLegal[0]), game);
    metrics.Record(game, follow);

    listener.Recorded.Should().HaveCount(8);
    listener.Recorded.Should().OnlyContain(m => m.Unit == "ms" && m.Tags.Keys.All(k => AllowedTags.Contains(k)));

    AssertNonPlay(listener.Recorded[0], 2400, "human", "bidding", "none");
    AssertNonPlay(listener.Recorded[1], 700, "human", "bidding", "none");
    AssertNonPlay(listener.Recorded[2], 1800, "human", "bidding", "none");   // asked with Dee, so from the Hoss too
    AssertNonPlay(listener.Recorded[3], 3100, "human", "trump", "none");
    AssertNonPlay(listener.Recorded[4], 1900, "human", "hoss_swap", "none");
    AssertNonPlay(listener.Recorded[5], 1500, "human", "hoss_swap", "none");

    listener.Recorded[6].Value.Should().Be(1250);
    listener.Recorded[6].Tags.Should().Equal(new Dictionary<string, object?>
    {
      ["actor"] = "human",
      ["stage"] = "play",
      ["bot_level"] = "none",
      ["trick_number"] = 1,
      ["is_lead"] = "true",
      ["forced"] = "false",
    });

    listener.Recorded[7].Value.Should().Be(800);
    listener.Recorded[7].Tags["trick_number"].Should().Be(1);
    listener.Recorded[7].Tags["is_lead"].Should().Be("false");
    listener.Recorded[7].Tags["forced"].Should().Be(deeLegal.Count == 1 ? "true" : "false");
  }

  [Fact]
  public void Subtract_taken_trick_animation_on_human_trick_leads_only_and_clamp_at_zero()
  {
    var clock = new StoppedClock();
    using var metrics = new TurnMetrics(clock);
    using var listener = new Capture(metrics);

    var game = PlayingTable(100002, botSeats: new Dictionary<Seat, BotLevel> { [new Seat(0)] = BotLevel.Hard });
    metrics.Record(game, [new V1.HandDealt(1, new Seat(1), game.Hands)]);

    // Complete trick 1: all 4 seats play; whoever wins leads trick 2.
    for (var i = 0; i < 4; i++)
    {
      clock.Advance(TimeSpan.FromMilliseconds(1000));
      var seat = game.CurrentSeat!.Value;
      var player = game.Players.Single(p => p.Seat == seat);
      var card = game.CurrentTrick!.LegalPlays(game.Hands[seat])[0];
      var ev = PlayCardDecider.Decide(new PlayCard(player.Id, card), game);
      metrics.Record(game, ev);
      game = HossGame.Fold(game, ev);
    }

    listener.Recorded.Clear();

    // Trick 2 lead: if human leads after 3000 ms, subtract TakenTrickAnimation (2268 ms) -> 732 ms.
    // Make sure we test both human (clamped + subtracted) and bot (no deduction).
    var leaderSeat = game.CurrentSeat!.Value;
    var leader = game.Players.Single(p => p.Seat == leaderSeat);
    var humanGame = leader.Bot is null ? game : game with
    {
      Players = [.. game.Players.Select(p => p.Seat == leaderSeat ? p with { Bot = null } : p)],
    };

    clock.Advance(TimeSpan.FromMilliseconds(3000));
    var leadCard = humanGame.CurrentTrick!.LegalPlays(humanGame.Hands[leaderSeat])[0];
    var leadEv = PlayCardDecider.Decide(new PlayCard(leader.Id, leadCard), humanGame);
    metrics.Record(humanGame, leadEv);

    var humanLead = listener.Recorded.Should().ContainSingle().Subject;
    humanLead.Value.Should().Be(3000 - TurnMetrics.TakenTrickAnimation.TotalMilliseconds);
    humanLead.Tags["trick_number"].Should().Be(2);
    humanLead.Tags["is_lead"].Should().Be("true");

    // Verify human lead faster than TakenTrickAnimation clamps at 0 ms, and bot lead has NO deduction.
    var game2 = PlayingTable(100003, botSeats: new Dictionary<Seat, BotLevel>
    {
      [new Seat(0)] = BotLevel.Easy,
      [new Seat(1)] = BotLevel.Medium,
      [new Seat(2)] = BotLevel.Hard,
      [new Seat(3)] = BotLevel.Easy,
    });
    metrics.Record(game2, [new V1.HandDealt(1, new Seat(1), game2.Hands)]);
    for (var i = 0; i < 4; i++)
    {
      clock.Advance(TimeSpan.FromMilliseconds(1200));
      var seat = game2.CurrentSeat!.Value;
      var player = game2.Players.Single(p => p.Seat == seat);
      var card = game2.CurrentTrick!.LegalPlays(game2.Hands[seat])[0];
      var ev = PlayCardDecider.Decide(new PlayCard(player.Id, card), game2);
      metrics.Record(game2, ev);
      game2 = HossGame.Fold(game2, ev);
    }

    listener.Recorded.Clear();
    clock.Advance(TimeSpan.FromMilliseconds(1300));
    var botLeaderSeat = game2.CurrentSeat!.Value;
    var botLeader = game2.Players.Single(p => p.Seat == botLeaderSeat);
    var botLeadEv = PlayCardDecider.Decide(new PlayCard(botLeader.Id, game2.Hands[botLeaderSeat][0]), game2);
    metrics.Record(game2, botLeadEv);

    var botLead = listener.Recorded.Should().ContainSingle().Subject;
    botLead.Value.Should().Be(1300, "bots do not wait for client TakenTrick CSS animations");
    botLead.Tags["actor"].Should().Be("bot");
    botLead.Tags["bot_level"].Should().Be(botLeader.Bot!.Value.ToString().ToLowerInvariant());

    // Human lead faster than TakenTrickAnimation clamps at 0 ms.
    var game3 = PlayingTable(100004);
    metrics.Record(game3, [new V1.HandDealt(1, new Seat(1), game3.Hands)]);
    for (var i = 0; i < 4; i++)
    {
      clock.Advance(TimeSpan.FromMilliseconds(500));
      var seat = game3.CurrentSeat!.Value;
      var player = game3.Players.Single(p => p.Seat == seat);
      var card = game3.CurrentTrick!.LegalPlays(game3.Hands[seat])[0];
      var ev = PlayCardDecider.Decide(new PlayCard(player.Id, card), game3);
      metrics.Record(game3, ev);
      game3 = HossGame.Fold(game3, ev);
    }

    listener.Recorded.Clear();
    clock.Advance(TimeSpan.FromMilliseconds(500));
    var fastSeat = game3.CurrentSeat!.Value;
    var fastPlayer = game3.Players.Single(p => p.Seat == fastSeat);
    var fastEv = PlayCardDecider.Decide(new PlayCard(fastPlayer.Id, game3.Hands[fastSeat][0]), game3);
    metrics.Record(game3, fastEv);
    listener.Recorded.Should().ContainSingle().Which.Value.Should().Be(0);
  }

  [Fact]
  public void Tag_forced_true_when_only_one_legal_card_remains_and_clear_clock_when_hand_ends()
  {
    var clock = new StoppedClock();
    using var metrics = new TurnMetrics(clock);
    using var listener = new Capture(metrics);

    var game = PlayingTable(100005);
    metrics.Record(game, [new V1.HandDealt(1, new Seat(1), game.Hands)]);

    while (game.Stage == GameStage.Playing)
    {
      clock.Advance(TimeSpan.FromMilliseconds(2500));
      var seat = game.CurrentSeat!.Value;
      var player = game.Players.Single(p => p.Seat == seat);
      var legal = game.CurrentTrick!.LegalPlays(game.Hands[seat]);
      var ev = PlayCardDecider.Decide(new PlayCard(player.Id, legal[0]), game);
      metrics.Record(game, ev);
      game = HossGame.Fold(game, ev);
    }

    listener.Recorded.Should().Contain(m => m.Tags["forced"] as string == "true");

    // After the hand ends, a turn with no subsequent HandDealt must not emit a bogus measurement.
    listener.Recorded.Clear();
    var nextHand = PlayingTable(100005);
    clock.Advance(TimeSpan.FromMinutes(10));
    var firstSeat = nextHand.CurrentSeat!.Value;
    var firstPlayer = nextHand.Players.Single(p => p.Seat == firstSeat);
    var orphanEv = PlayCardDecider.Decide(new PlayCard(firstPlayer.Id, nextHand.Hands[firstSeat][0]), nextHand);
    metrics.Record(nextHand, orphanEv);
    listener.Recorded.Should().BeEmpty("the clock was cleared when the previous hand ended");
  }

  [Fact]
  public void Reset_clock_on_leave_bot_takeover_and_player_return_and_map_all_bot_levels()
  {
    var clock = new StoppedClock();
    using var metrics = new TurnMetrics(clock);
    using var listener = new Capture(metrics);

    var game = ReadyTable(100006);
    var dealt = Deal(game);
    metrics.Record(game, dealt);
    game = HossGame.Fold(game, dealt);

    // Cid (seat 2) leaves while it is their turn -> clock cleared.
    var cid = game.Players.Single(p => p.Seat == new Seat(2));
    var ann = game.Players.Single(p => p.Seat == new Seat(0));
    clock.Advance(TimeSpan.FromMinutes(5));
    var left = LeaveGameDecider.Decide(new LeaveGame(cid.Id), game);
    metrics.Record(game, left);
    game = HossGame.Fold(game, left);

    // Stand-in Easy bot takes Cid's seat -> fresh timer starts now (not 5 minutes ago).
    clock.Advance(TimeSpan.FromMinutes(2));
    var took = ReplaceWithBotDecider.Decide(new ReplaceWithBot(ann.Id, 2, BotLevel.Easy), game);
    metrics.Record(game, took);
    game = HossGame.Fold(game, took);

    clock.Advance(TimeSpan.FromMilliseconds(1200));
    var bid = PlaceBidDecider.Decide(new PlaceBid(cid.Id, Bid.One), game);
    metrics.Record(game, bid);
    game = HossGame.Fold(game, bid);

    var botBid = listener.Recorded.Should().ContainSingle().Subject;
    AssertNonPlay(botBid, 1200, "bot", "bidding", "easy");

    // Cid returns to their seat -> fresh timer starts now.
    clock.Advance(TimeSpan.FromSeconds(30));
    var returned = ReturnToSeatDecider.Decide(new ReturnToSeat(cid.Id), game);
    metrics.Record(game, returned);
    game = HossGame.Fold(game, returned);

    clock.Advance(TimeSpan.FromMilliseconds(900));
    var dee = game.Players.Single(p => p.Seat == new Seat(3));
    var deeBid = PlaceBidDecider.Decide(new PlaceBid(dee.Id, Bid.Pass), game);
    metrics.Record(game, deeBid);

    listener.Recorded.Should().HaveCount(2);
    AssertNonPlay(listener.Recorded[1], 900, "human", "bidding", "none");

    // BotTookSeat outside a turn stage (Lobby/ReadyToDeal) is ignored cleanly.
    var lobbyGame = ReadyTable(100007);
    metrics.Record(lobbyGame, [new V1.BotTookSeat(new Seat(2), "Bot", BotLevel.Hard, ann.Id)]);
    metrics.Record(lobbyGame, [new V1.GameCreated(new GameId(100007))]);
    listener.Recorded.Should().HaveCount(2);
  }

  [Fact]
  public void Prune_stale_game_clocks_once_max_entries_is_reached()
  {
    var clock = new StoppedClock();
    using var metrics = new TurnMetrics(clock);
    using var listener = new Capture(metrics);

    var sample = ReadyTable(1);
    var dealt = Deal(sample);
    for (var id = 1; id <= TurnMetrics.MaxEntries; id++)
      metrics.Record(sample with { GameId = new GameId(id) }, dealt);

    clock.Advance(TurnMetrics.StaleAfter + TimeSpan.FromMinutes(1));

    // Adding a new game triggers pruning of all stale clocks; an old pruned game emits nothing on its next turn.
    var fresh = ReadyTable(TurnMetrics.MaxEntries + 1);
    metrics.Record(fresh, dealt);

    var staleGame = HossGame.Fold(sample with { GameId = new GameId(1) }, dealt);
    var cid = staleGame.Players.Single(p => p.Seat == new Seat(2)).Id;
    metrics.Record(staleGame, PlaceBidDecider.Decide(new PlaceBid(cid, Bid.One), staleGame));
    listener.Recorded.Should().BeEmpty("game 1's stale clock was pruned");
  }

  [Fact]
  public void Wire_every_turn_endpoint_and_bot_handler_to_turn_metrics()
  {
    var clock = new StoppedClock();
    using var metrics = new TurnMetrics(clock);
    using var listener = new Capture(metrics);
    var shuffler = new Shuffler(new Random(42));
    using var bots = new BotMetrics(clock);
    using var answerTime = Table.AnswerTime();

    var game = ReadyTable(100008);
    var (_, dealEvents, _) = DealHandEndpoint.Post(100008, new DealHand(new PlayerId(2)), shuffler, game);
    TurnTimes.AfterCommit(game, dealEvents, metrics);
    game = HossGame.Fold(game, dealEvents);

    clock.Advance(TimeSpan.FromMilliseconds(1000));
    var (_, bidEvents, _) = PlaceBidEndpoint.Post(new(100008, 3, new BidRequest(Bid.Hoss)), game, answerTime);
    TurnTimes.AfterCommit(game, bidEvents, metrics);
    game = HossGame.Fold(game, bidEvents);

    foreach (var other in new[] { 4, 1, 2 })
    {
      clock.Advance(TimeSpan.FromMilliseconds(1000));
      var (_, passEvents, _) = PlaceBidEndpoint.Post(new(100008, other, new BidRequest(Bid.Pass)), game, answerTime);
      TurnTimes.AfterCommit(game, passEvents, metrics);
      game = HossGame.Fold(game, passEvents);
    }

    clock.Advance(TimeSpan.FromMilliseconds(1000));
    var (_, trumpEvents, _) = SelectTrumpEndpoint.Post(new(100008, 3, new TrumpRequest(Suit.Hearts)), game);
    TurnTimes.AfterCommit(game, trumpEvents, metrics);
    game = HossGame.Fold(game, trumpEvents);

    clock.Advance(TimeSpan.FromMilliseconds(1000));
    var (_, askEvents, _) = AskPartnerCardEndpoint.Post(new(100008, 3, new PartnerCardBody(PartnerCardRequest.BestCard, null, game.Hands[new Seat(2)][0])), game);
    TurnTimes.AfterCommit(game, askEvents, metrics);
    game = HossGame.Fold(game, askEvents);

    clock.Advance(TimeSpan.FromMilliseconds(1000));
    var (_, giveEvents, _) = GivePartnerCardEndpoint.Post(new(100008, 1, new GiveCardBody(game.Hands[new Seat(0)][0])), game);
    TurnTimes.AfterCommit(game, giveEvents, metrics);
    game = HossGame.Fold(game, giveEvents);

    clock.Advance(TimeSpan.FromMilliseconds(1000));
    var (_, playEvents, _) = PlayCardEndpoint.Post(new(100008, 3, new CardRequest(game.Hands[new Seat(2)][0])), game);
    TurnTimes.AfterCommit(game, playEvents, metrics);
    game = HossGame.Fold(game, playEvents);

    // Seat 3 (Dee) leaves, is replaced by a Hard bot (which plays via BotTurnHandler), then returns.
    var (_, leaveEvents, _) = LeaveGameEndpoint.Post(100008, 4, game);
    TurnTimes.AfterCommit(game, leaveEvents, metrics);
    game = HossGame.Fold(game, leaveEvents);

    var (_, replaceEvents, _) = ReplaceWithBotEndpoint.Post(new(100008, 1, new ReplaceWithBotRequest(3, BotLevel.Hard)), game);
    TurnTimes.AfterCommit(game, replaceEvents, metrics);
    game = HossGame.Fold(game, replaceEvents);

    clock.Advance(TimeSpan.FromMilliseconds(1400));
    var (botEvents, _) = BotTurnHandler.Handle(new BotTurn(100008, new Seat(3), game.Version), game, shuffler, bots, answerTime, new Wolverine.Envelope(), NullLogger<BotTurn>.Instance);
    BotTurnHandler.AfterCommit(game, botEvents, metrics);
    game = HossGame.Fold(game, botEvents);

    var (_, returnEvents, _) = ReturnToSeatEndpoint.Post(100008, 4, game);
    TurnTimes.AfterCommit(game, returnEvents, metrics);

    listener.Recorded.Should().HaveCount(9);
    listener.Recorded[^1].Value.Should().Be(1400);
    listener.Recorded[^1].Tags["actor"].Should().Be("bot");
    listener.Recorded[^1].Tags["bot_level"].Should().Be("hard");
    listener.Recorded[^1].Tags["stage"].Should().Be("play");
  }

  [Fact]
  public void Time_an_answer_to_a_Hoss_that_ran_out_of_time_as_one_persons_bid()
  {
    var clock = new StoppedClock();
    using var metrics = new TurnMetrics(clock);
    using var listener = new Capture(metrics);
    using var bots = new BotMetrics(clock);
    using var answerTime = Table.AnswerTime();
    var game = ReadyTable(100009);
    foreach (var events in new[] { Deal(game), [new V1.BidPlaced(new PlayerId(3), Bid.Hoss)] })
    {
      metrics.Record(game, events);
      game = HossGame.Fold(game, events);
    }
    listener.Recorded.Clear();

    clock.Advance(TimeSpan.FromMilliseconds(3500));
    var (passes, _) = BotTurnHandler.Handle(BotTurn.TimeUp(game)!, game, new Shuffler(new Random(42)), bots, answerTime, new Wolverine.Envelope(), NullLogger<BotTurn>.Instance);
    BotTurnHandler.AfterCommit(game, passes, metrics);

    passes.OfType<V1.BidPlaced>().Should().HaveCount(3, "nobody answered, so all three pass");
    AssertNonPlay(listener.Recorded.Should().ContainSingle().Subject, 3500, "human", "bidding", "none");
  }

  private static void AssertNonPlay(Captured m, double expectedMs, string actor, string stage, string botLevel)
  {
    m.Value.Should().Be(expectedMs);
    m.Tags.Should().Equal(new Dictionary<string, object?>
    {
      ["actor"] = actor,
      ["stage"] = stage,
      ["bot_level"] = botLevel,
    });
  }

  private static HossGame ReadyTable(int gameId, IReadOnlyDictionary<Seat, BotLevel>? botSeats = null)
  {
    var players = new[]
    {
      SeatPlayer(1, "Ann", 0, botSeats),
      SeatPlayer(2, "Bob", 1, botSeats),
      SeatPlayer(3, "Cid", 2, botSeats),
      SeatPlayer(4, "Dee", 3, botSeats),
    };
    return new HossGame(GameId.StreamKeyFor(gameId), new GameId(gameId), players)
    {
      Stage = GameStage.ReadyToDeal,
      Dealer = new Seat(1),
      CurrentSeat = new Seat(1),
    };
  }

  private static SeatedPlayer SeatPlayer(int id, string name, int seat, IReadOnlyDictionary<Seat, BotLevel>? bots) =>
    new(new PlayerId(id), name, new Seat(seat), true) { Bot = bots is not null && bots.TryGetValue(new Seat(seat), out var b) ? b : null };

  private static IReadOnlyList<object> Deal(HossGame game) =>
    DealHandDecider.Decide(new DealHand(new PlayerId(2)), [.. Deck.All], game);

  private static HossGame PlayingTable(int gameId, IReadOnlyDictionary<Seat, BotLevel>? botSeats = null)
  {
    var game = ReadyTable(gameId, botSeats);
    game = HossGame.Fold(game, Deal(game));
    game = HossGame.Fold(game, PlaceBidDecider.Decide(new PlaceBid(new PlayerId(3), Bid.One), game));
    game = HossGame.Fold(game, PlaceBidDecider.Decide(new PlaceBid(new PlayerId(4), Bid.Pass), game));
    game = HossGame.Fold(game, PlaceBidDecider.Decide(new PlaceBid(new PlayerId(1), Bid.Pass), game));
    game = HossGame.Fold(game, PlaceBidDecider.Decide(new PlaceBid(new PlayerId(2), Bid.Pass), game));
    game = HossGame.Fold(game, SelectTrumpDecider.Decide(new SelectTrump(new PlayerId(3), Suit.Hearts), game));
    return game;
  }

  private sealed record Captured(double Value, string? Unit, Dictionary<string, object?> Tags);

  private sealed class Capture : IDisposable
  {
    private readonly MeterListener _listener = new();

    public Capture(TurnMetrics _)
    {
      _listener.InstrumentPublished = (instrument, listener) =>
      {
        if (instrument.Meter.Name == TurnMetrics.MeterName && instrument.Name == TurnMetrics.MetricName)
          listener.EnableMeasurementEvents(instrument);
      };
      _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
      {
        var dict = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var tag in tags)
          dict[tag.Key] = tag.Value;
        Recorded.Add(new Captured(value, instrument.Unit, dict));
      });
      _listener.Start();
    }

    public List<Captured> Recorded { get; } = [];

    public void Dispose() => _listener.Dispose();
  }

  private sealed class StoppedClock : TimeProvider
  {
    private DateTimeOffset _now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
  }
}
