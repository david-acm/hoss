using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.Bots;
using Hoss.Tests.Replay;
using Hoss.Telemetry;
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
  private static readonly TimeSpan ThinksABit = TimeSpan.FromSeconds(10);

  /// <summary>How long the server that stays may take to pick up what the stopped one left in the queue: Wolverine's recovery, up to about 45 s.</summary>
  private static readonly TimeSpan HandOver = TimeSpan.FromSeconds(90);

  private static readonly GameScore AlmostWon = new(GameScore.WinningScore - 1, GameScore.WinningScore - 1);

  private const string Alone = " alone", AllPassed = "bid after three passes";

  /// <summary>What people do at a table, a hand played alone (a Hoss) apart from the others. Each version does each of these to a table the other one has just moved.</summary>
  private static readonly string[] Moves =
  [
    $"{BotDecision.Bid}", AllPassed, $"{BotDecision.NameTrump}", $"{BotDecision.Play}", "leave", "stand in", "return",
    $"{BotDecision.NameTrump}{Alone}", $"{BotDecision.AskPartner}{Alone}", $"{BotDecision.GiveCard}{Alone}", $"{BotDecision.Play}{Alone}",
  ];

  /// <summary>What a move can lead to. Each version stores each of these.</summary>
  private static readonly string[] Outcomes = ["the bidding ends", "someone plays alone", "a Hoss is doubled", "a card is swapped away", "a trick is won", "a hand is scored", "the game is won"];

  private static readonly string[] AfterAHoss = [.. Moves.Where(move => move.EndsWith(Alone, StringComparison.Ordinal)), "someone plays alone", "a Hoss is doubled", "a card is swapped away"];

  private static readonly bool[] Versions = [true, false];   // the previous one, the new one

  [DeployOverlapFact]
  public async Task Keep_a_table_whole_while_both_versions_move_it()
  {
    await using var database = await Fixture.EmptyDatabaseAsync();
    await using var previous = new PreviousServer(Fixture.ConnectionString, dealDelay: TimeSpan.Zero);
    await previous.StartAsync();   // on its own tables, as in a deploy; the new version starts in the middle of the first hand
    var together = false;
    var table = new SharedTable(Fixture, previous);
    await table.CreateAsync(onPrevious: true);
    var dice = new Random(7);
    var handedOver = new HashSet<(string Move, bool ToPrevious)>();   // the moves one version made on a table the other left
    var reached = new HashSet<(string Outcome, bool ByPrevious)>();
    var last = false;
    var hands = 0;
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
      if (!together && game.CurrentTrick is { Plays.Count: 2 })
      {
        await Fixture.StartFromZero();
        together = true;
      }
      if (game.Stage == GameStage.Finished)
      {
        await EitherAsync("rematch", on => table.RematchAsync(on, player: 1));
        await EveryoneReadyAsync();
        continue;
      }

      // Every hand starts one made bid from winning, so the games end.
      if (together && game.Stage == GameStage.ReadyToDeal && game.Scores != AlmostWon)
      {
        await using var session = Store.LightweightSession();
        session.Events.Append(game.Id, new V1.HandScored(Team.NorthSouth, 0, AlmostWon));
        await session.SaveChangesAsync();
        continue;
      }

      // Every other hand all pass, up to the dealer, who has to bid. In the others, now and then the player to bid leaves and a
      // bot stands in; the player is back once cards are played.
      var allPass = hands % 2 == 0;
      var away = game.Players.FirstOrDefault(p => p.Left);
      var next = game.Players.First(p => p.Seat == game.ToMove[0]);
      if (away is { Waiting: true })
        await EitherAsync("stand in", on => table.StandInAsync(on, by: game.Players.First(p => p.IsPerson).Id.Value, away.Seat));
      else if (away is not null && game.Stage == GameStage.Playing)
        await EitherAsync("return", on => table.PressAsync(on, away.Id.Value, "return"));
      else if (away is null && game.Stage == GameStage.Bidding && !allPass && dice.Next(4) == 0)
        await EitherAsync("leave", on => table.PressAsync(on, next.Id.Value, "leave"));
      else if (BotView.DecisionFor(game, next.Seat) is var decision && decision == BotDecision.Deal)
      {
        hands++;
        await OnAsync(previous: !together, on => table.MoveAsync(on, game, next, dice));   // the new version's deck is the test's own
      }
      else
      {
        if (decision is BotDecision.Bid or BotDecision.Play)
          await table.MayDoTheSameAsync(game, next);   // before the new version starts too: its rules are in this process
        // Many a Hoss until each version has seen all that follows one, few after that: they are seldom made.
        var hosses = missing.Any(m => AfterAHoss.Any(m.StartsWith)) ? 2 : 20;
        var move = game.LoneSeat is not null ? $"{decision}{Alone}"
          : decision == BotDecision.Bid && game.Bids.Count == 3 && game.Bids.All(b => b.Bid == Bid.Pass) ? AllPassed : $"{decision}";
        await EitherAsync(move, on => table.MoveAsync(on, game, next, dice, hosses, pass: allPass));
      }
    }

    table.Broken.Should().BeEmpty("a saved game is what its events make it, whichever version saved it");
    await SteadyState.NoDeadLettersAsync(Host);

    // Each kind of move first goes to the version that did not make the last one, then to the one that has reached less. With
    // both level, the moves go to the one whose table the other still has to take over for some kind of move.
    Task EitherAsync(string move, Func<bool, Task> make)
    {
      var ahead = reached.Count(r => r.ByPrevious) - reached.Count(r => !r.ByPrevious);
      if (!together)
        return OnAsync(previous: true, make);
      var toTakeOver = Versions.Select(v => Moves.Count(m => !handedOver.Contains((m, !v)))).ToList();   // [on the previous, on the new]
      return OnAsync(handedOver.Add((move, !last)) ? !last
        : ahead != 0 ? ahead < 0
        : toTakeOver[0] != toTakeOver[1] ? toTakeOver[0] > toTakeOver[1]
        : dice.Next(2) == 0, make);
    }

    async Task OnAsync(bool previous, Func<bool, Task> move)
    {
      var before = await table.ReadAsync();
      await move(last = previous);
      await BotsAreDoneAsync(table);
      var after = await table.CheckAsync(byPrevious: previous);
      reached.UnionWith(Reached(before, after).Select(outcome => (outcome, previous)));
      if (together)
        await table.OpenAsync(onPrevious: !previous, player: 1);   // the other version's players see the move
    }

    async Task EveryoneReadyAsync()
    {
      foreach (var player in Enumerable.Range(1, 4))
        await EitherAsync("ready", on => table.PressAsync(on, player, "ready"));
    }
  }

  private static bool Doubled(HossGame game) => game.Bids.Any(b => b.Bid == Bid.DoubleHoss);

  private static IEnumerable<string> Reached(HossGame before, HossGame after)
  {
    if (before.Stage == GameStage.Bidding && after.WinningBid is not null)
      yield return after.LoneSeat is null ? "the bidding ends" : "someone plays alone";
    if (!Doubled(before) && Doubled(after))
      yield return "a Hoss is doubled";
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
  /// A whole deploy at a table where a bot deals the next hand, or with the previous version coming up beside the new one a
  /// rollback. The version that starts deals at once, though the other's bot is about to (its sweep, BotRecovery): one of the two may count.
  /// The next time the other stops while its bot waits, so the deal is made from the message it leaves in the queue.
  /// </summary>
  [DeployOverlapTheory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task Go_on_when_one_version_takes_over_from_the_other(bool deploy)
  {
    Fixture.BotsThink(TimeSpan.Zero, deal: deploy ? TimeSpan.Zero : ThinksABit);
    await using var database = deploy ? await Fixture.EmptyDatabaseAsync() : null;
    await using var previous = new PreviousServer(Fixture.ConnectionString, dealDelay: deploy ? ThinksABit : TimeSpan.Zero);
    var table = new SharedTable(Fixture, previous);
    var dice = new Random(7);
    var (leaving, taking) = (deploy, !deploy);   // whether each is the previous version
    var taken = new List<int>();   // the hands the version that takes over has to deal

    if (deploy)
      await previous.StartAsync();
    await table.PlayWithBotsAsync(leaving);
    var game = await PlayUntilABotDealsAsync();
    await (deploy ? Fixture.StartFromZero() : previous.StartAsync());
    await TakesTheDealAsync("started");

    game = await PlayUntilABotDealsAsync();
    await (deploy ? previous.StopAsync() : Fixture.ScaleToZeroAsync());
    var dealt = await TakesTheDealAsync("was left alone");

    await table.MoveAsync(taking, dealt, PersonToMove(dealt), dice);
    await BotsAreDoneAsync(table);
    await table.CheckAsync(taking);
    table.Broken.Should().BeEmpty("a saved game is what its events make it, whichever version saved it");
    // Only the new version's log is read, by its fields: the previous one's is text, in the words of its day.
    Fixture.Logs.For<GameMilestones>().Where(line => Equals(line.Properties.GetValueOrDefault("Milestone"), nameof(V1.HandDealt))
        && Equals(line.Properties.GetValueOrDefault("GameId"), table.GameId)).Select(line => line.Properties["HandNumber"])
      .Should().BeEquivalentTo(deploy ? taken : Enumerable.Range(1, dealt.HandNumber).Except(taken),
        $"these are the new version's deals: the {SharedTable.Version(taking)} version deals {string.Join(" and ", taken)}, and the other one the rest");
    if (!deploy)
      await Fixture.StartFromZero();
    await SteadyState.NoDeadLettersAsync(Host);

    async Task<HossGame> PlayUntilABotDealsAsync()
    {
      var now = await BotsAreDoneAsync(table);
      while (!BotDealsNext(now))
      {
        await table.MoveAsync(leaving, now, PersonToMove(now), dice);
        now = await BotsAreDoneAsync(table);
      }
      return await table.CheckAsync(leaving);
    }

    async Task<HossGame> TakesTheDealAsync(string when)
    {
      var hand = game.HandNumber + 1;
      taken.Add(hand);
      return await table.UntilAsync(now => now.HandNumber == hand && now.ToMove.Count > 0 && BotTurn.Due(now) is null, HandOver,
        $"the {SharedTable.Version(taking)} version to deal hand {hand}, once it {when}");
    }
  }

  /// <summary>Lets the bots move, on whichever server the last move was made, up to a person's turn or a deal between hands.</summary>
  private static Task<HossGame> BotsAreDoneAsync(SharedTable table) =>
    table.UntilAsync(game => BotTurn.Due(game) is null || BotDealsNext(game), TimeSpan.FromSeconds(20), "a bot to move");

  private static bool BotDealsNext(HossGame game) =>
    game is { Stage: GameStage.ReadyToDeal, HandNumber: > 0 } && game.Players.Single(p => p.Seat == game.Dealer).Bot is not null;

  private static SeatedPlayer PersonToMove(HossGame game) => game.Players.Single(p => p.IsPerson && game.ToMove.Contains(p.Seat));
}
