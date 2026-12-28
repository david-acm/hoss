using System.Diagnostics;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.WebTests.Harness.Chaos;
using Microsoft.Extensions.Logging;
using Xunit.Abstractions;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// The seeded exploratory chaos run (#98): one seed picks a table (0-4 people, the rest Easy or Medium bots), how each
/// person plays (legal moves, plus a share of illegal taps, double taps, late taps and leaving), how long to play and a
/// schedule of faults from the harness's seams; the run plays it on the real host and checks the steady state after
/// every fault clears and at the end. Not part of any PR run: <c>Category=ChaosExplore</c> runs only with
/// <c>CHAOS_SEED</c> set (the nightly workflow, or a repro), one seed after another on the chaos collection's one SQL
/// Server container.
/// <para>
/// Determinism: the plan comes from the seed alone; every person's choice is seeded by the seed, the stream version it
/// is made at and the attempt (<see cref="ExplorePlan.Dice"/>); the bots' own dice are seeded by game, version and seat;
/// and every deal is the seed's deck for that hand (<see cref="ChaosDeals"/>). Every bot turn waits at a hold until the
/// run lets it go, so the run knows exactly where the stream is when it injects a fault or moves a person. A replay of a
/// seed prints the same schedule and the same outcome fingerprint.
/// </para>
/// </summary>
[Trait("Category", "ChaosExplore")]
public class ExploreShould(ChaosAppFixture fixture, ITestOutputHelper output) : ChaosExperiment(fixture)
{
  /// <summary>How long a due bot may take to reach its turn (its driver, its retries, a restarted host's recovery).</summary>
  private static readonly TimeSpan BotPatience = TimeSpan.FromSeconds(15);

  /// <summary>How long one seed may run before it is called stuck.</summary>
  private static readonly TimeSpan SeedLimit = TimeSpan.FromMinutes(8);

  public static IEnumerable<object[]> Seeds() => ExploreSeeds.FromEnvironment().Select(seed => new object[] { seed });

  [ExploreTheory]
  [MemberData(nameof(Seeds))]
  public async Task Keep_the_steady_state_through_a_seeded_run(int seed)
  {
    var run = new Run(this, ExplorePlan.For(seed));
    output.WriteLine($"CHAOS_SEED={seed}");
    output.WriteLine($"schedule: {run.Plan}");
    var clock = Stopwatch.StartNew();
    try
    {
      await run.PlayAsync().WaitAsync(SeedLimit);
      var ledger = await LedgerAsync(run.Plan.GameId);
      var outcome = $"PASS {ExploreAudit.Fingerprint(ledger)} v{ledger.Version}, {ledger.Count<V1.HandScored>()} hand(s) scored, "
                    + $"won: {ledger.Data.OfType<V1.GameWon>().SingleOrDefault()?.Team.ToString() ?? "no"}, {run.Checks} checks, {clock.Elapsed.TotalSeconds:0.0}s";
      output.WriteLine($"outcome: {outcome}");
      run.Trail.ForEach(output.WriteLine);
      var taps = string.Join(", ", new[] { "illegal", "out of turn", "double tap", "late tap", "leaves", "replaces", "returns", "comes back" }
        .Select(kind => $"{kind} {run.Trail.Count(line => line.Contains(kind, StringComparison.Ordinal))}"));
      output.WriteLine($"people: {taps}");
      await ExploreSeeds.SaveAsync(seed, $"{outcome}\nschedule: {run.Plan}\npeople: {taps}\n{string.Join("\n", run.Faults)}\n");
    }
    catch (Exception failure)
    {
      var dump = await DumpAsync(run, failure, clock.Elapsed);
      output.WriteLine(dump);
      await ExploreSeeds.SaveAsync(seed, dump);
      throw;
    }
    finally
    {
      await run.StopBotsAsync();
    }
  }

  private async Task<string> DumpAsync(Run run, Exception failure, TimeSpan elapsed)
  {
    var gameId = run.Plan.GameId;
    var ledger = await Safely(() => LedgerAsync(gameId));
    var deadLetters = await Safely(() => SteadyState.DeadLettersAsync(Host));
    var errors = Fixture.Logs.All.Where(e => e.Level >= LogLevel.Error).TakeLast(15).Select(e => $"  {e.Category}: {string.Join(", ", e.Properties.Select(p => $"{p.Key}={p.Value}"))}");
    return string.Join("\n", (string[])
    [
      $"FAIL seed {run.Plan.Seed} after {elapsed.TotalSeconds:0.0}s, {run.Checks} checks",
      $"invariant: {failure.GetType().Name}: {failure.Message}",
      $"schedule: {run.Plan}",
      "faults injected:", .. run.Faults.Select(f => $"  {f}"),
      "last steps:", .. run.Trail.TakeLast(40).Select(s => $"  {s}"),
      $"ledger: {ledger?.ToString() ?? "(unreadable)"}",
      $"fingerprint: {(ledger is null ? "-" : ExploreAudit.Fingerprint(ledger))}",
      $"dead letters: {(deadLetters is null ? "(unreadable)" : string.Join("; ", deadLetters))}",
      "error logs:", .. errors,
      $"repro: CHAOS_SEED={run.Plan.Seed} dotnet test tests/Hoss.WebTests --filter Category=ChaosExplore",
      "",
    ]);
  }

  private static async Task<T?> Safely<T>(Func<Task<T>> read) where T : class
  {
    try
    {
      return await read();
    }
    catch (Exception)
    {
      return null;
    }
  }

  /// <summary>One seed's run: the table, the people's pages, the bot gate and the fault schedule as it plays out.</summary>
  private sealed class Run(ExploreShould test, ExplorePlan plan)
  {
    private readonly List<(ExplorePerson Person, ChaosPlayer Page)> _people = [];
    private readonly Queue<ExploreFault> _due = new(plan.Faults);
    private readonly Dictionary<long, int> _attempts = [];
    private readonly Dictionary<ChaosPlayer, long> _away = [];
    private readonly List<object> _staged = [];
    private readonly HashSet<int> _failedReaders = [];
    private ChaosBotStand _gate = null!;
    private (ExploreFault Fault, long Until)? _duplicating;
    private bool _secondInstance;
    private bool _checkDue;
    private int _dbFaults;
    private int _pauseErrors;
    private int _readErrors;
    private readonly HashSet<ChaosExchange> _cutOff = new(ReferenceEqualityComparer.Instance);

    public ExplorePlan Plan => plan;
    public List<string> Trail { get; } = [];
    public List<string> Faults { get; } = [];
    public int Checks { get; private set; }

    private int Code => plan.GameId;
    private ChaosAppFixture Fixture => test.Fixture;
    private ChaosPlayer[] Pages => [.. _people.Select(p => p.Page)];

    public async Task PlayAsync()
    {
      Fixture.Deals.KeyBy(plan.Seed);
      _gate = test.Bots.HoldAll(Code);   // every bot turn waits here until the run lets it go
      await SeatTheTableAsync();

      for (var step = 0; step < 5_000; step++)
      {
        if (_gate.HasArrived)
        {
          if (await BotStepAsync())
            return;
          continue;
        }

        var server = await test.ReadServerAsync(Code);
        if (Done(server))
        {
          await CheckAsync("end");
          return;
        }

        if (SteadyState.SeatToMove(server) is not { } seat)
          throw new InvalidOperationException($"No seat is to move at v{server.Version} ({server.Stage}), and the game is not over.");

        var at = server.Players.Single(p => p.Seat == seat);
        if (at.Bot is not null)
          await WaitForTheBotAsync(server);
        else if (at.Left)
          await WaitingSeatStepAsync(server, at);
        else
          await PersonStepAsync(server, _people.Single(p => p.Page.PlayerId == at.PlayerId));
      }

      throw new InvalidOperationException($"The run did not finish in 5000 steps: {await test.LedgerAsync(Code)}");
    }

    private bool Done(GameResponse server) =>
      server.Stage == GameStage.Finished || server.Stage == GameStage.ReadyToDeal && server.HandNumber >= plan.Hands;

    // --- The table ---

    private async Task SeatTheTableAsync()
    {
      _staged.Add(new V1.GameCreated(new GameId(Code)));
      if (plan.People.Count == 0)
        _staged.AddRange(plan.Bots.Select(object (b, i) => new V1.BotSeated(new PlayerId(i + 1), $"Bot {i + 1}", new Seat(i).Team, new Seat(i), b.Level)));

      await using (var session = test.Store.LightweightSession())
      {
        session.Events.StartStream<HossGame>(Hoss.Domain.GameId.StreamKeyFor(Code), [.. _staged]);
        await session.SaveChangesAsync();
      }

      if (plan.People.Count == 0)
      {
        await ChaosTable.KickAsync(test.Host, Code);
        Note("four bots seated through the store");
        return;
      }

      foreach (var person in plan.People)
      {
        var page = test.Player(person.Name);
        _people.Add((person, page));
        await page.OpenAsync(Code);
        await page.SitDownAsync(person.Team);
      }

      foreach (var (team, level) in plan.Bots)
        (await _people[0].Page.AddBotAsync(team, level)).Should().BeTrue($"{_people[0].Person.Name} adds a {level} bot to {team}");
      foreach (var (_, page) in _people)
        await page.ReadyAsync();
      Note($"seated: {string.Join(", ", _people.Select(p => $"{p.Person.Name}=player {p.Page.PlayerId}"))}");
    }

    // --- Steps ---

    /// <summary>
    /// A bot turn waits at the gate: the stream is quiet. Check if due, inject what is due, let it go. Returns true when
    /// the run is over instead (the turn stays at the gate, so the final check sees a quiet table).
    /// </summary>
    private async Task<bool> BotStepAsync()
    {
      var server = await test.ReadServerAsync(Code);
      if (Done(server))
      {
        await CheckAsync("end, a bot turn at the gate");
        return true;
      }

      var held = _gate;   // the standing hold: every other bot turn of the game keeps waiting while the step checks
      await ReturnsDueAsync(server.Version);
      if (_checkDue)
        await CheckAsync($"v{server.Version}, a bot turn at the gate");

      var faults = await InjectAsync(server.Version, mover: null);
      Note($"v{server.Version} {server.Stage}: bot turn let go");
      await ActAsync(faults, () =>
      {
        held.Release();
        return Task.CompletedTask;
      });
      return false;
    }

    /// <summary>
    /// A bot is to move by the last read: its turn must reach the gate within <see cref="BotPatience"/>, unless the table
    /// has moved on meanwhile (the read was taken while the last move was still committing). Waits on the gate and on push
    /// attempts (every commit pushes), never on a timer.
    /// </summary>
    private async Task WaitForTheBotAsync(GameResponse server)
    {
      using var window = new CancellationTokenSource(BotPatience);
      while (!_gate.HasArrived)
      {
        var pushed = test.Pushes.NextAttemptAsync(window.Token);   // taken before reading, so no push is missed
        var now = await test.ReadServerAsync(Code);
        if (now.Version != server.Version)
          return;
        if (window.IsCancellationRequested)
          throw new InvalidOperationException(
            $"No stuck table: the bot on seat {SteadyState.SeatToMove(server)} was to move at v{server.Version} ({server.Stage}) and its turn never came within {BotPatience.TotalSeconds:0}s");
        await Task.WhenAny(_gate.ReachedWithin(BotPatience), pushed);
      }
    }

    /// <summary>A person is to move: converge, check if due, inject, let the others tap, then the mover plays as seeded.</summary>
    private async Task PersonStepAsync(GameResponse server, (ExplorePerson Person, ChaosPlayer Page) mover)
    {
      var version = server.Version;
      var attempt = _attempts[version] = _attempts.GetValueOrDefault(version) + 1;
      if (attempt > 8)
        throw new InvalidOperationException($"No stuck table: {mover.Person.Name} was to move at v{version} and could not get a move through in 8 tries (last error: {mover.Page.Session.Error})");

      await ReturnsDueAsync(version);
      await ConvergeAsync();
      if (_checkDue)
        await CheckAsync($"v{version}, {mover.Person.Name} to move");
      mover.Page.HasLegalMove.Should().BeTrue($"{mover.Person.Name} is to move at v{version} ({server.Stage}) and the page must offer a legal move");

      var dice = plan.Dice(version, _people.IndexOf(mover), attempt);
      await OthersTapAsync(dice, exceptFor: mover.Page);

      var strategy = mover.Person.Strategy;
      if (dice.NextDouble() < strategy.Illegal && IllegalTap(mover.Page, dice) is { } illegal)
      {
        Note($"v{version} {mover.Person.Name}: illegal {illegal.What}");
        await illegal.Tap();
      }

      var faults = await InjectAsync(version, mover.Page);   // after the taps: a person's fault is for the mover's move

      if (server.Stage is GameStage.Bidding or GameStage.Playing && dice.NextDouble() < strategy.Leave)
      {
        await ActAsync(faults, () => LeaveAsync(mover.Page, dice, version));
        return;
      }

      var (what, move) = Choose(mover.Page, dice);
      var twice = dice.NextDouble() < strategy.DoubleTap;
      Note($"v{version} {mover.Person.Name}: {what}{(twice ? " (double tap)" : "")}");
      await ActAsync(faults, () => twice ? Task.WhenAll(move(), move()) : move());

      if (dice.NextDouble() < strategy.LateTap)
      {
        Note($"v{version} {mover.Person.Name}: late tap, {what} again");
        await move();
      }
    }

    /// <summary>The seat to move waits for its person, who left: someone gives it to a bot, or the person comes back.</summary>
    private async Task WaitingSeatStepAsync(GameResponse server, PlayerView seat)
    {
      var version = server.Version;
      await ConvergeAsync();
      if (_checkDue)
        await CheckAsync($"v{version}, seat {seat.Seat} waits");

      var dice = plan.Dice(version, 100 + seat.Seat);
      var leaver = _people.Single(p => p.Page.PlayerId == seat.PlayerId).Page;
      var others = Pages.Where(p => p != leaver && p.View?.CanReplace(seat.Seat) == true).ToArray();
      if (others.Length > 0 && dice.NextDouble() < 0.6)
      {
        var by = others[dice.Next(others.Length)];
        var level = dice.Next(2) == 0 ? BotLevel.Easy : BotLevel.Medium;
        Note($"v{version} {by.Name}: replaces {leaver.Name} on seat {seat.Seat} with a {level} bot");
        (await by.ReplaceWithBotAsync(seat.Seat, level)).Should().BeTrue($"{by.Name} may give the waiting seat to a bot ({by.Session.Error})");
        return;
      }

      Note($"v{version} {leaver.Name}: returns to the waiting seat");
      _away.Remove(leaver);
      (await leaver.ReturnAsync()).Should().BeTrue($"{leaver.Name} may return to the seat they left ({leaver.Session.Error})");
    }

    private async Task LeaveAsync(ChaosPlayer page, Random dice, long version)
    {
      var back = version + dice.Next(3, 60);
      Note($"v{version} {page.Name}: leaves (back at v{back} or when the seat is needed)");
      if (await page.LeaveAsync())
        _away[page] = back;
    }

    /// <summary>People who left and whose time away is up take their seat back (bot or not).</summary>
    private async Task ReturnsDueAsync(long version)
    {
      foreach (var (page, back) in _away.Where(a => a.Value <= version).ToArray())
      {
        Note($"v{version} {page.Name}: comes back");
        _away.Remove(page);
        await page.ReturnAsync();
      }
    }

    /// <summary>The people not to move send what their stage invites, out of turn, each by their own share of illegal taps.</summary>
    private async Task OthersTapAsync(Random dice, ChaosPlayer? exceptFor)
    {
      foreach (var (person, page) in _people)
        if (page != exceptFor && !_away.ContainsKey(page) && dice.NextDouble() < person.Strategy.Illegal && IllegalTap(page, dice) is { } tap)
        {
          Note($"  {person.Name}: out of turn, {tap.What}");
          await tap.Tap();
        }
    }

    // --- Moves ---

    /// <summary>The mover's legal move, seeded: a pass more often than not, a random bid, suit, swap or playable card.</summary>
    private static (string What, Func<Task> Move) Choose(ChaosPlayer page, Random dice)
    {
      var v = page.View!;
      switch (v.Stage)
      {
        case GameStage.ReadyToDeal:
          return ("deal", page.DealAsync);
        case GameStage.Bidding:
          var bid = v.LegalBids.Contains(Bid.Pass) && dice.NextDouble() < 0.6 ? Bid.Pass : v.LegalBids[dice.Next(v.LegalBids.Count)];
          return ($"bid {bid}", () => page.BidAsync(bid));
        case GameStage.SelectingTrump:
          var suit = Enum.GetValues<Suit>()[dice.Next(4)];
          return ($"trump {suit}", () => page.NameTrumpAsync(suit));
        case GameStage.Exchanging when v.IsAskingPartner:
          var ask = dice.Next(3) switch
          {
            0 => new PartnerAsk(PartnerCardRequest.Skip, null),
            1 => new PartnerAsk(PartnerCardRequest.BestCard, null),
            _ => new PartnerAsk(PartnerCardRequest.BestOf, Enum.GetValues<Suit>()[dice.Next(4)]),
          };
          Card? discard = ask.Request == PartnerCardRequest.Skip ? null : v.Hand[dice.Next(v.Hand.Count)];
          return ($"ask {ask.Request} {ask.Suit}, discard {discard}", () => page.AskPartnerAsync(ask, discard));
        case GameStage.Exchanging:
          var gift = v.Swap.SuggestedGift ?? v.Hand[dice.Next(v.Hand.Count)];
          return ($"give {gift}", () => page.GiveAsync(gift));
        default:
          var playable = v.Hand.Where(v.Playable.Contains).ToArray();
          var card = playable[dice.Next(playable.Length)];
          return ($"play {card}", () => page.PlayAsync(card));
      }
    }

    /// <summary>Something the page lets a person tap that the rules refuse (out of turn, or not a legal option), or null.</summary>
    private static (string What, Func<Task> Tap)? IllegalTap(ChaosPlayer page, Random dice)
    {
      if (page.View is not { Seated: true } v)
        return null;
      var mine = page.HasLegalMove;
      switch (v.Stage)
      {
        case GameStage.ReadyToDeal when !v.IsDealer:
          return ("deal", page.DealAsync);
        case GameStage.Bidding:
          var refused = Enum.GetValues<Bid>().Where(b => !v.LegalBids.Contains(b)).ToArray();
          if (refused.Length == 0)
            return null;
          var bid = refused[dice.Next(refused.Length)];
          return ($"bid {bid}", () => page.BidAsync(bid));
        case GameStage.SelectingTrump when !mine:
          var suit = Enum.GetValues<Suit>()[dice.Next(4)];
          return ($"trump {suit}", () => page.NameTrumpAsync(suit));
        case GameStage.Exchanging when !v.IsAskingPartner:
          return ("skip the swap", () => page.AskPartnerAsync(new PartnerAsk(PartnerCardRequest.Skip, null), null));
        case GameStage.Playing when v.Hand.Count > 0:
          var unplayable = mine ? v.Hand.Where(c => !v.Playable.Contains(c)).ToArray() : [.. v.Hand];
          if (unplayable.Length == 0)
            return null;
          var card = unplayable[dice.Next(unplayable.Length)];
          return ($"play {card}", () => page.PlayAsync(card));
        default:
          return null;
      }
    }

    // --- Faults ---

    /// <summary>A fault injected at this step, and what ends it once the step's action has run.</summary>
    private sealed record Injected(ExploreFault Fault, ChaosHold? Hold = null, int PauseMs = 0, bool StopsTheHost = false);

    /// <summary>Injects every fault due at <paramref name="version"/> (a person's fault waits for a person's move).</summary>
    private async Task<List<Injected>> InjectAsync(long version, ChaosPlayer? mover)
    {
      if (_duplicating is { } duplicating && version >= duplicating.Until)
      {
        test.Pushes.StopDuplicating(Code);
        _duplicating = null;
        Faults.Add($"v{version} {duplicating.Fault}: cleared");
        _checkDue = true;
      }

      var injected = new List<Injected>();
      var postponed = new List<ExploreFault>();
      while (_due.TryPeek(out var next) && next.AtVersion <= version)
      {
        var fault = _due.Dequeue();
        if (fault.NeedsAPerson && mover is null)
        {
          postponed.Add(fault);
          continue;
        }

        Faults.Add($"v{version} {fault}{(mover is null ? " (bot step)" : $" ({mover.Name} to move)")}");
        injected.Add(await InjectAsync(fault, version, mover));
        _checkDue = true;
      }

      foreach (var fault in _due.ToArray())
        postponed.Add(fault);
      _due.Clear();
      foreach (var fault in postponed.OrderBy(f => f.AtVersion).ThenBy(f => f.Index))
        _due.Enqueue(fault);
      return injected;
    }

    private async Task<Injected> InjectAsync(ExploreFault fault, long version, ChaosPlayer? mover)
    {
      switch (fault.Kind)
      {
        case ExploreFaultKind.HoldPush:
          return new(fault, test.Pushes.Hold(Code));
        case ExploreFaultKind.DuplicatePushes:
          test.Pushes.Duplicate(Code);
          _duplicating = (fault, version + fault.Length);
          return new(fault);
        case ExploreFaultKind.FailPushes:
          test.Pushes.Fail(Code, fault.Times);
          return new(fault);
        case ExploreFaultKind.HoldNotification:
          return new(fault, test.Notifications.Hold(Code, fault.Chain));
        case ExploreFaultKind.FailLoads:
          test.Loads.Fail(Code, fault.Chain, fault.Times);
          return new(fault);
        case ExploreFaultKind.HoldBotTurn:
          await OthersTapAsync(plan.Dice(version, 200), exceptFor: mover);   // the late taps while the bot thinks
          return new(fault);
        case ExploreFaultKind.FailBotTurns:
          test.Bots.Fail(Code, fault.Times);
          return new(fault);
        case ExploreFaultKind.HoldCommit:
          return new(fault, test.Commits.Hold(Code));
        case ExploreFaultKind.FailCommit:
          test.Commits.FailWithDatabaseError(Code);
          _dbFaults++;
          return new(fault);
        case ExploreFaultKind.ConflictCommits:
          test.Commits.FailWithConcurrencyConflict(Code, fault.Times);
          return new(fault);
        case ExploreFaultKind.DelayResponse:
          return new(fault, mover!.Http.HoldResponse(r => r.Method == HttpMethod.Post));
        case ExploreFaultKind.LoseResponse:
          mover!.Http.LoseResponse(r => r.Method == HttpMethod.Post);
          return new(fault);
        case ExploreFaultKind.FailRead:
          _readErrors += test.Loads.ReadFailuresFor(Code, mover!.PlayerId!.Value);   // arming again starts a new count
          test.Loads.FailRead(Code, mover.PlayerId!.Value);
          _failedReaders.Add(mover.PlayerId!.Value);
          return new(fault);
        case ExploreFaultKind.Restart or ExploreFaultKind.Kill when fault.Length == 1:
          return new(fault, test.Commits.HoldAll(Code), StopsTheHost: true);   // the host stops while the step's commit waits
        case ExploreFaultKind.Restart:
          await Fixture.RestartAsync();
          await PagesReloadAsync();
          return new(fault);
        case ExploreFaultKind.Kill:
          await Fixture.KillAsync();
          await PagesReloadAsync();
          return new(fault);
        case ExploreFaultKind.SecondInstance:
          if (!_secondInstance)
            await Fixture.StartSecondInstanceAsync();
          _secondInstance = true;
          return new(fault);
        case ExploreFaultKind.PauseDatabase:
          return new(fault, PauseMs: fault.Length);
        default:
          throw new ArgumentOutOfRangeException(nameof(fault), fault.Kind, null);
      }
    }

    /// <summary>
    /// Runs the step's action under its faults: inside a database pause if one is due; a held push, notification,
    /// commit or response is let go once it has been reached (or at once, if the action never reaches it).
    /// </summary>
    private async Task ActAsync(List<Injected> faults, Func<Task> action)
    {
      Task acting;
      if (faults.FirstOrDefault(f => f.PauseMs > 0) is { } pause)
      {
        var before = Fixture.Responses.All.Count;
        await Fixture.PauseDatabaseAsync();
        acting = Task.Run(action);
        await Task.Delay(pause.PauseMs);   // the length of the fault, not a wait for something to happen
        await Fixture.UnpauseDatabaseAsync();
        await acting;
        _pauseErrors += Fixture.Responses.All.Skip(before).Count(r => (int)r.Status >= 500);
      }
      else
      {
        acting = action();
      }

      foreach (var held in faults.Where(f => f.Hold is not null))
      {
        try
        {
          await held.Hold!.ReachedWithin(ChaosHold.Patience);
          if (held.StopsTheHost)
          {
            // A request cut off by the stop is the stop's doing: whatever status it got counts as injected.
            var answered = Fixture.Responses.All.Count;
            if (held.Fault.Kind == ExploreFaultKind.Kill)
            {
              // A crash takes the open transaction with it: no commit from this step (a concurrent double-tap included)
              // may land on the dying host, so fail the barrier as a dropped connection and lift it once the step exits.
              var aborted = new ChaosDatabaseException($"Injected: host killed while the commit to game {Code} waited");
              await Fixture.KillAsync();
              held.Hold.Fail(aborted);
              await Task.WhenAny(acting, Task.Delay(ChaosHold.Patience));   // the cut-off command answers, or is lost
              test.Commits.ReleaseAll(Code, held.Hold);
            }
            else
            {
              // A deploy drains: every request in flight finishes, then the host stops with what the commit cascaded
              // (push, bot driver) still to do. Stopping first would let a commit land on a host already gone.
              var before = (await test.ReadServerAsync(Code)).Version;
              test.Commits.ReleaseAll(Code, held.Hold);
              held.Hold.Release();
              await Safely(async () =>
              {
                await SteadyState.BotMovesAsync(() => test.ReadServerAsync(Code), test.Pushes, [], before, ChaosHold.Patience);
                return this;
              });
              await Task.WhenAny(acting, Task.Delay(ChaosHold.Patience));   // double-tapped requests finish before the stop
              await Fixture.RestartAsync();
            }

            foreach (var cut in Fixture.Responses.All.Skip(answered).Where(r => (int)r.Status >= 500))
              _cutOff.Add(cut);   // the stopped host's answer: in production nobody receives it
            await PagesReloadAsync();
            Faults.Add($"  {held.Fault.Kind}: the host stopped while the commit waited");
          }
          else
            Faults.Add($"  {held.Fault.Kind}: reached, let go");
        }
        catch (TimeoutException)
        {
          Faults.Add($"  {held.Fault.Kind}: not reached by this step, let go");
        }
        finally
        {
          if (held.StopsTheHost)
            test.Commits.ReleaseAll(Code, held.Hold!);
          held.Hold!.Release();
        }
      }

      await acting;
    }

    // --- Checks ---

    private async Task PagesReloadAsync()
    {
      foreach (var page in Pages)
        await page.RefreshAsync();
    }

    /// <summary>
    /// Every page shows the server's table. With a second instance running its players miss that instance's pushes until
    /// their next read (accepted: ADR 0006, one app copy), so each page reads first.
    /// </summary>
    private async Task ConvergeAsync()
    {
      if (_secondInstance)
        await PagesReloadAsync();
      await test.ConvergeAsync(Code, Pages);
    }

    /// <summary>The run's steady state (the issue's six invariants), on a quiet table.</summary>
    private async Task CheckAsync(string where)
    {
      _checkDue = false;
      Checks++;
      Note($"check: {where}");
      await ConvergeAsync();                                                                 // 4. every page converges

      var server = await test.ReadServerAsync(Code);                                         // 1, 2. the game can go on
      if (server.Stage != GameStage.Finished && SteadyState.SeatToMove(server) is { } seat)
      {
        var at = server.Players.Single(p => p.Seat == seat);
        if (at.Bot is null && at.Left)
          Pages.Should().Contain(p => p.View != null && (p.View.CanReplace(seat) || p.PlayerId == at.PlayerId && p.View.IsAway),
            $"seat {seat} waits for its player: someone can give it to a bot, or the player can come back");
        else if (at.Bot is null)
          _people.Single(p => p.Page.PlayerId == at.PlayerId).Page.HasLegalMove.Should().BeTrue(
            $"{at.Name} (seat {seat}) is to move at v{server.Version} ({server.Stage}) and the page must offer a legal move");
      }

      var ledger = await test.LedgerAsync(Code);                                             // 3. scores and tricks are the fold
      SteadyState.Consistent(ledger);
      await SteadyState.FoldEqualsSnapshotAsync(test.Store, () => test.ReadServerAsync(Code), Code);
      ExploreAudit.ExactlyOnce(ledger, Fixture.Responses.All, _staged);                       // 6. exactly once
      ExploreAudit.ServerErrorsWithin(Fixture.Responses.All.Where(r => !_cutOff.Contains(r)), InjectedServerErrors());          // 5. no 5xx but the injected ones
      SteadyState.Monotonic(Pages);
      Pages.SelectMany(p => p.PushFaults).Should().BeEmpty("every push a page received was applied");
      await SteadyState.NoDeadLettersAsync(test.Host);                                         // 5. no dead letters
    }

    private int InjectedServerErrors() =>
      _dbFaults + _pauseErrors + _readErrors + _failedReaders.Sum(viewer => test.Loads.ReadFailuresFor(Code, viewer));

    /// <summary>
    /// Ends the run with no bot turn in flight: bots stop thinking (a day), and a turn still at the gate plays its one
    /// move now, while the game is still stored, so nothing of this seed fails after the next seed's reset.
    /// </summary>
    public async Task StopBotsAsync()
    {
      Fixture.BotsThink(TimeSpan.FromDays(1));
      if (_gate is null || !_gate.HasArrived)
        return;
      var server = await Safely(() => test.ReadServerAsync(Code));
      _gate.Release();
      if (server is not null)
        await Safely(async () =>
        {
          await SteadyState.BotMovesAsync(() => test.ReadServerAsync(Code), test.Pushes, [], server.Version);
          return server;
        });
    }

    private readonly Stopwatch _clock = Stopwatch.StartNew();

    private void Note(string line) => Trail.Add($"{_clock.Elapsed.TotalSeconds,6:0.00}s {line}");
  }
}
