using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Tests.Replay;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.Extensions.DependencyInjection;
using Wolverine.Runtime.Handlers;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// The seconds of a deploy when the previous version's server and this one run together on one database: a table that both
/// move, and a table whose server stops while a bot waits to deal. What a failure means, and what to do about it:
/// docs/deploy-overlap.md. The previous version is the commit this change is merged into, built by
/// <c>tests/scripts/previous-server.sh</c>; without it these tests are skipped.
/// </summary>
[Trait("Category", "Chaos")]
public class DeployOverlapShould(ChaosAppFixture fixture) : ChaosExperiment(fixture)
{
  private static readonly TimeSpan ThinksABit = TimeSpan.FromSeconds(4);

  /// <summary>How long the server that stays may take to pick up what the stopped one left in the queue: Wolverine's recovery, about 20 s.</summary>
  private static readonly TimeSpan HandOver = TimeSpan.FromSeconds(90);

  private static readonly GameScore AlmostWon = new(GameScore.WinningScore - 1, GameScore.WinningScore - 1);

  private const string Alone = " alone";

  /// <summary>What people do at a table, a hand played alone (a Hoss) apart from the others. Each version does each of these to a table the other one has just moved.</summary>
  private static readonly string[] Moves =
  [
    $"{BotDecision.Bid}", $"{BotDecision.NameTrump}", $"{BotDecision.Play}", "leave", "stand in", "return",
    $"{BotDecision.NameTrump}{Alone}", $"{BotDecision.AskPartner}{Alone}", $"{BotDecision.GiveCard}{Alone}", $"{BotDecision.Play}{Alone}",
  ];

  /// <summary>What a move can lead to. Each version stores each of these.</summary>
  private static readonly string[] Outcomes = ["the dealer has to bid", "the bidding ends", "someone plays alone", "a card is swapped away", "a trick is won", "a hand is scored", "the game is won"];

  private static readonly bool[] Versions = [true, false];   // the previous one, the new one

  [DeployOverlapFact]
  public async Task Keep_a_table_whole_while_both_versions_move_it()
  {
    await using var previous = await StartPreviousAsync(dealDelay: TimeSpan.Zero);
    var table = new SharedTable(Fixture, previous, await Host.SeedGameAsync(505_050, []));
    var dice = new Random(7);
    var handedOver = new HashSet<(string Move, bool ToPrevious)>();   // the moves one version made on a table the other left
    var reached = new HashSet<(string Outcome, bool ByPrevious)>();
    var last = false;
    foreach (var (name, team) in new[] { ("Ann", Team.NorthSouth), ("Bob", Team.EastWest), ("Cid", Team.NorthSouth), ("Dee", Team.EastWest) })
      await EitherAsync("join", on => table.JoinAsync(on, name, team));
    await EveryoneReadyAsync();

    for (var moves = 0; ; moves++)
    {
      var game = await table.ReadAsync();
      string[] missing =
      [
        .. Moves.SelectMany(move => Versions.Where(v => !handedOver.Contains((move, v))).Select(v => $"{move} on the {SharedTable.Version(v)} version, after the other's move")),
        .. Outcomes.SelectMany(outcome => Versions.Where(v => !reached.Contains((outcome, v))).Select(v => $"{outcome} on the {SharedTable.Version(v)} version")),
      ];
      moves.Should().BeLessThan(800, $"both versions get to do all that happens at a table; missing: {string.Join(", ", missing)}");

      if (missing.Length == 0)
        break;
      if (game.Stage == GameStage.Finished)
      {
        await EitherAsync("rematch", on => table.RematchAsync(on, player: 1));
        await EveryoneReadyAsync();
        continue;
      }

      // Every hand starts one made bid from winning, so the games end.
      if (game.Stage == GameStage.ReadyToDeal && game.Scores != AlmostWon)
      {
        await using var session = Store.LightweightSession();
        session.Events.Append(game.Id, new V1.HandScored(Team.NorthSouth, 0, AlmostWon));
        await session.SaveChangesAsync();
        continue;
      }

      // Now and then the player to bid leaves and a bot stands in; the player is back once cards are played.
      var away = game.Players.FirstOrDefault(p => p.Left);
      var next = game.Players.First(p => p.Seat == game.ToMove[0]);
      if (away is { Waiting: true })
        await EitherAsync("stand in", on => table.StandInAsync(on, by: game.Players.First(p => p.IsPerson).Id.Value, away.Seat));
      else if (away is not null && game.Stage == GameStage.Playing)
        await EitherAsync("return", on => table.PressAsync(on, away.Id.Value, "return"));
      else if (away is null && game.Stage == GameStage.Bidding && dice.Next(8) == 0)
        await EitherAsync("leave", on => table.PressAsync(on, next.Id.Value, "leave"));
      else if (BotView.DecisionFor(game, next.Seat) is var decision && decision == BotDecision.Deal)
        await OnAsync(previous: false, on => table.MoveAsync(on, game, next, dice));   // the test's own deck, so the games are the same on every run
      else
      {
        if (decision is BotDecision.Bid or BotDecision.Play)
          await table.MayDoTheSameAsync(game, next);
        // Many a Hoss until each version has swapped a card, few after that: they are seldom made.
        var swapped = Versions.All(v => reached.Contains(("a card is swapped away", v)) && handedOver.Contains(($"{BotDecision.GiveCard}{Alone}", v)));
        await EitherAsync($"{decision}{(game.LoneSeat is null ? "" : Alone)}", on => table.MoveAsync(on, game, next, dice, hosses: swapped ? 20 : 2));
      }
    }

    table.Broken.Should().BeEmpty("a saved game is what its events make it, whichever version saved it");
    await SteadyState.NoDeadLettersAsync(Host);

    // Each kind of move first goes to the version that did not make the last one, then to the one that has reached less.
    Task EitherAsync(string move, Func<bool, Task> make)
    {
      var ahead = reached.Count(r => r.ByPrevious) - reached.Count(r => !r.ByPrevious);
      return OnAsync(handedOver.Add((move, !last)) ? !last : ahead == 0 ? dice.Next(2) == 0 : ahead < 0, make);
    }

    async Task OnAsync(bool previous, Func<bool, Task> move)
    {
      var before = await table.ReadAsync();
      await move(last = previous);
      await BotsAreDoneAsync(table);
      var after = await table.CheckAsync(byPrevious: previous);
      reached.UnionWith(Reached(before, after).Select(outcome => (outcome, previous)));
      await table.OpenAsync(onPrevious: !previous, player: 1);   // the other version's players see the move
    }

    async Task EveryoneReadyAsync()
    {
      foreach (var player in Enumerable.Range(1, 4))
        await EitherAsync("ready", on => table.PressAsync(on, player, "ready"));
    }
  }

  private static IEnumerable<string> Reached(HossGame before, HossGame after)
  {
    if (before.Stage == GameStage.Bidding && before.Bids.Count == 3 && before.Bids.All(b => b.Bid == Bid.Pass) && after.Bids.Count != 3)
      yield return "the dealer has to bid";
    if (before.Stage == GameStage.Bidding && after.WinningBid is not null)
      yield return after.LoneSeat is null ? "the bidding ends" : "someone plays alone";
    if (!before.Discarded && after.Discarded)
      yield return "a card is swapped away";
    if (after.TricksTaken.Count > before.TricksTaken.Count)
      yield return "a trick is won";
    if (after.History.Count > before.History.Count)
      yield return after.Winner is null ? "a hand is scored" : "the game is won";
  }

  /// <summary>
  /// The moves above store what they always did. What a new move stores is in the newest recorded games (tests/Hoss.Tests/Replay
  /// insists on that): the previous version must know every event there and every name in it, for it works out each move
  /// from all the events of the game, and leaves out one it has no class for.
  /// </summary>
  [DeployOverlapFact]
  public void Store_only_what_the_previous_version_can_read()
  {
    using var previous = new PreviousClasses();

    Samples.All.Select(Samples.Load).SelectMany(sample => sample.Events.Select(e => (Class: sample.DotNetTypes[e.Alias], e.Data))).Distinct()
      .Select(e => previous.Refuse(e.Class, e.Data)).Where(refused => refused is not null).Distinct()
      .Should().BeEmpty("the previous version still moves games while this one does, and again after a rollback: ship the reading first, then the storing (docs/deploy-overlap.md)");
  }

  /// <summary>
  /// The tables above leave a bot's turn in the queue. The other messages stay there only when a server is killed, or stops
  /// while a learner holds the table; whichever server is left handles them.
  /// </summary>
  [DeployOverlapFact]
  public void Queue_only_what_the_previous_version_can_handle()
  {
    using var previous = new PreviousClasses();
    var messages = Host.Services.GetRequiredService<HandlerGraph>().Chains.Select(chain => chain.MessageType)
      .Where(message => message.Assembly == typeof(BotTurn).Assembly).Distinct().ToList();

    messages.Should().Contain(typeof(BotTurn));
    messages.Select(previous.RefuseMessage).Where(refused => refused is not null)
      .Should().BeEmpty("a message this version leaves in the queue may be the previous one's to handle: ship the handling first, then the sending (docs/deploy-overlap.md)");
  }

  /// <summary>
  /// The end of a deploy: a bot waits to deal on the server that stops, so the one that stays must deal, from the message
  /// the other left in the queue. With the new version stopping it is a rollback.
  /// </summary>
  [DeployOverlapTheory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task Go_on_when_the_server_a_bot_waits_on_stops(bool previousStops)
  {
    await using var previous = await StartPreviousAsync(dealDelay: previousStops ? ThinksABit : TimeSpan.Zero);
    Fixture.BotsThink(TimeSpan.Zero, deal: previousStops ? TimeSpan.Zero : ThinksABit);
    var table = new SharedTable(Fixture, previous, gameId: 0);
    var dice = new Random(7);
    await table.PlayWithBotsAsync(onPrevious: !previousStops);

    var game = await BotsAreDoneAsync(table);
    while (!BotDealsNext(game))
    {
      await table.MoveAsync(previousStops, game, PersonToMove(game), dice);
      game = await BotsAreDoneAsync(table);
    }
    await table.CheckAsync(byPrevious: previousStops);

    if (previousStops)
      await previous.StopAsync();
    else
      await Fixture.ScaleToZeroAsync();
    var dealt = await table.UntilAsync(now => now.HandNumber > game.HandNumber && now.ToMove.Count > 0 && BotTurn.Due(now) is null, HandOver,
      $"the {(previousStops ? "new" : "previous")} version to deal hand {game.HandNumber + 1}, which a bot was about to when the other version stopped");

    await table.MoveAsync(!previousStops, dealt, PersonToMove(dealt), dice);
    await BotsAreDoneAsync(table);
    await table.CheckAsync(byPrevious: !previousStops);
    table.Broken.Should().BeEmpty("a saved game is what its events make it, whichever version saved it");
    if (!previousStops)
      await Fixture.StartFromZero();
    await SteadyState.NoDeadLettersAsync(Host);
  }

  /// <summary>Lets the bots move, on whichever server the last move was made, up to a person's turn or a deal between hands.</summary>
  private static Task<HossGame> BotsAreDoneAsync(SharedTable table) =>
    table.UntilAsync(game => BotTurn.Due(game) is null || BotDealsNext(game), TimeSpan.FromSeconds(20), "a bot to move");

  private static bool BotDealsNext(HossGame game) =>
    game is { Stage: GameStage.ReadyToDeal, HandNumber: > 0 } && game.Players.Single(p => p.Seat == game.Dealer).Bot is not null;

  private static SeatedPlayer PersonToMove(HossGame game) => game.Players.Single(p => p.IsPerson && game.ToMove.Contains(p.Seat));

  private Task<PreviousServer> StartPreviousAsync(TimeSpan dealDelay) => PreviousServer.StartAsync(Fixture.ConnectionString, dealDelay);
}
