using Hoss.Domain;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>The faults a seeded run (#98) injects, each from a seam of the chaos harness.</summary>
public enum ExploreFaultKind
{
  /// <summary>The next push is held (<see cref="ChaosHubFaults.Hold"/>), then released.</summary>
  HoldPush,

  /// <summary>Every push goes out twice (<see cref="ChaosHubFaults.Duplicate"/>) for <see cref="ExploreFault.Length"/> versions.</summary>
  DuplicatePushes,

  /// <summary>The next <see cref="ExploreFault.Times"/> pushes fail (<see cref="ChaosHubFaults.Fail"/>); delivery retries them.</summary>
  FailPushes,

  /// <summary>The next <c>GameChanged</c> waits on the push or bot-driver chain (<see cref="ChaosNotificationGates"/>).</summary>
  HoldNotification,

  /// <summary>The next <see cref="ExploreFault.Times"/> loads of a handler chain fail (<see cref="ChaosLoadFaults.Fail"/>).</summary>
  FailLoads,

  /// <summary>While the next bot turn is held, every person taps (a late tap: their page still shows the move before).</summary>
  HoldBotTurn,

  /// <summary>The next <see cref="ExploreFault.Times"/> bot turns fail with a database error (<see cref="ChaosBotGates.Fail"/>).</summary>
  FailBotTurns,

  /// <summary>The next commit is held (<see cref="ChaosCommitFaults.Hold"/>), then released.</summary>
  HoldCommit,

  /// <summary>The next commit fails with a database error (a person's command answers 503; a bot turn retries).</summary>
  FailCommit,

  /// <summary>The next <see cref="ExploreFault.Times"/> commits lose an optimistic-concurrency race (a person's command only).</summary>
  ConflictCommits,

  /// <summary>The mover's response is held on the way back (<see cref="ClientHttpFaults.HoldResponse"/>), then released.</summary>
  DelayResponse,

  /// <summary>The mover's response is lost (<see cref="ClientHttpFaults.LoseResponse"/>): applied, but the page never hears.</summary>
  LoseResponse,

  /// <summary>A person's next read fails on the server (<see cref="ChaosLoadFaults.FailRead"/>).</summary>
  FailRead,

  /// <summary>
  /// A deploy: the host stops gracefully and a new one starts (<see cref="ChaosAppFixture.RestartAsync"/>), at a quiet
  /// step, or (<see cref="ExploreFault.Length"/> 1) while the step's commit is held.
  /// </summary>
  Restart,

  /// <summary>A crash (<see cref="ChaosAppFixture.KillAsync"/>), at a quiet step or (<see cref="ExploreFault.Length"/> 1) mid-commit.</summary>
  Kill,

  /// <summary>A second instance starts on the same database (<see cref="ChaosAppFixture.StartSecondInstanceAsync"/>).</summary>
  SecondInstance,

  /// <summary>The database freezes for <see cref="ExploreFault.Length"/> ms (<see cref="ChaosAppFixture.PauseDatabaseAsync"/>).</summary>
  PauseDatabase,
}

/// <summary>
/// One fault of a run's schedule: <see cref="Kind"/>, injected at the first step that sees the stream at version
/// <see cref="AtVersion"/> or later (a person-only fault waits for the next person's move). <see cref="Times"/>,
/// <see cref="Chain"/> and <see cref="Length"/> are the kind's parameters.
/// </summary>
public sealed record ExploreFault(int Index, long AtVersion, ExploreFaultKind Kind, int Times = 1, ChaosChain Chain = ChaosChain.Push, int Length = 0)
{
  /// <summary>Faults that act on a person's own command or page, so wait for a person to move.</summary>
  public bool NeedsAPerson => Kind is ExploreFaultKind.ConflictCommits or ExploreFaultKind.DelayResponse
    or ExploreFaultKind.LoseResponse or ExploreFaultKind.FailRead;

  public override string ToString() => Kind switch
  {
    ExploreFaultKind.DuplicatePushes => $"#{Index} v{AtVersion} {Kind} for {Length} versions",
    ExploreFaultKind.FailPushes or ExploreFaultKind.FailBotTurns or ExploreFaultKind.ConflictCommits => $"#{Index} v{AtVersion} {Kind} x{Times}",
    ExploreFaultKind.HoldNotification => $"#{Index} v{AtVersion} {Kind} on {Chain}",
    ExploreFaultKind.FailLoads => $"#{Index} v{AtVersion} {Kind} on {Chain} x{Times}",
    ExploreFaultKind.PauseDatabase => $"#{Index} v{AtVersion} {Kind} {Length} ms",
    ExploreFaultKind.Restart or ExploreFaultKind.Kill when Length == 1 => $"#{Index} v{AtVersion} {Kind} while the step's commit waits",
    _ => $"#{Index} v{AtVersion} {Kind}",
  };
}

/// <summary>How one person plays: the share of steps where they tap something illegal, double-tap, tap late, or leave.</summary>
public sealed record ExploreStrategy(double Illegal, double DoubleTap, double LateTap, double Leave)
{
  public override string ToString() => $"illegal {Illegal:0.00}, double {DoubleTap:0.00}, late {LateTap:0.00}, leave {Leave:0.00}";
}

/// <summary>A person at the table: their name, the team they sit down on, and how they play.</summary>
public sealed record ExplorePerson(string Name, Team Team, ExploreStrategy Strategy);

/// <summary>
/// Everything a seeded run (#98) will do, chosen from the seed alone before the run starts: the table (0-4 people, the
/// rest Easy or Medium bots), each person's strategy, how many hands to play (or to the end of the game) and the fault
/// schedule. The same seed is always the same plan; the moves themselves are seeded by the seed and the stream version
/// (<see cref="Dice"/>), so a run that is replayed makes the same choices at the same points.
/// </summary>
public sealed record ExplorePlan(int Seed, int GameId, IReadOnlyList<ExplorePerson> People, IReadOnlyList<(Team Team, BotLevel Level)> Bots,
  int Hands, IReadOnlyList<ExploreFault> Faults)
{
  /// <summary>A hand limit that stands for "play until the game is won" (a game ends long before it).</summary>
  public const int ToTheEnd = 40;

  private static readonly string[] Names = ["Ann", "Bob", "Cid", "Dee"];

  public static ExplorePlan For(int seed)
  {
    var rng = new Random(seed);

    var people = Weighted(rng, (0, 15), (1, 35), (2, 25), (3, 15), (4, 10));
    var seats = Enumerable.Range(0, Seat.Count).OrderBy(_ => rng.Next()).ToArray();
    var personSeats = seats.Take(people).Order().ToArray();
    var botSeats = seats.Skip(people).Order().ToArray();
    ExplorePerson[] persons =
    [
      .. personSeats.Select((seat, i) => new ExplorePerson(Names[i], TeamOf(seat), new ExploreStrategy(
        Illegal: Pick(rng, 0, 0.1, 0.25), DoubleTap: Pick(rng, 0, 0.1, 0.25), LateTap: Pick(rng, 0, 0.1, 0.25), Leave: Pick(rng, 0, 0.02, 0.05)))),
    ];
    (Team, BotLevel)[] bots = [.. botSeats.Select(seat => (TeamOf(seat), rng.Next(2) == 0 ? BotLevel.Easy : BotLevel.Medium))];

    var hands = rng.Next(4) == 0 ? ToTheEnd : rng.Next(1, 4);
    var horizon = hands == ToTheEnd ? 250 : 12 + hands * 40;   // about where the run's last fault can still land
    var count = rng.Next(10) == 0 ? 0 : rng.Next(1, 6);
    var kinds = Enum.GetValues<ExploreFaultKind>()
      .Where(k => people > 0 || k is not (ExploreFaultKind.ConflictCommits or ExploreFaultKind.DelayResponse or ExploreFaultKind.LoseResponse or ExploreFaultKind.FailRead))
      .ToArray();
    var faults = Enumerable.Range(0, count)
      .Select(_ => Fault(rng, kinds[rng.Next(kinds.Length)], rng.Next(8, horizon)))
      .OrderBy(f => f.AtVersion)
      .Select((f, i) => f with { Index = i + 1 })
      .ToArray();

    return new ExplorePlan(seed, 100_000 + (int)((uint)seed % 900_000), persons, bots, hands, faults);
  }

  /// <summary>
  /// The randomness of one choice in the run, from the seed, the stream version the choice is made at, who makes it
  /// and how many times it was tried at that version: a replay makes the same choice at the same point.
  /// </summary>
  public Random Dice(long version, int who, int attempt = 0) =>
    new(unchecked(Seed * 1_000_003 ^ (int)(version * 7_919) ^ (who * 104_729) ^ (attempt * 15_485_863)));

  public override string ToString() =>
    $"seed {Seed}, game {GameId}, {(Hands == ToTheEnd ? "to the end" : $"{Hands} hand(s)")}; "
    + $"people: [{string.Join("; ", People.Select(p => $"{p.Name} {p.Team} ({p.Strategy})"))}]; "
    + $"bots: [{string.Join(", ", Bots.Select(b => $"{b.Level} {b.Team}"))}]; "
    + $"faults: [{string.Join("; ", Faults)}]";

  private static ExploreFault Fault(Random rng, ExploreFaultKind kind, long at) => kind switch
  {
    ExploreFaultKind.DuplicatePushes => new(0, at, kind, Length: rng.Next(2, 12)),
    ExploreFaultKind.FailPushes or ExploreFaultKind.FailBotTurns => new(0, at, kind, Times: rng.Next(1, 4)),
    ExploreFaultKind.ConflictCommits => new(0, at, kind, Times: rng.Next(1, 4)),
    ExploreFaultKind.HoldNotification => new(0, at, kind, Chain: rng.Next(2) == 0 ? ChaosChain.Push : ChaosChain.BotDriver),
    ExploreFaultKind.FailLoads => new(0, at, kind, Times: rng.Next(1, 3), Chain: (ChaosChain)rng.Next(3)),
    ExploreFaultKind.PauseDatabase => new(0, at, kind, Length: rng.Next(500, 3_000)),
    ExploreFaultKind.Restart or ExploreFaultKind.Kill => new(0, at, kind, Length: rng.Next(2)),
    _ => new(0, at, kind),
  };

  private static Team TeamOf(int seat) => new Seat(seat).Team;

  private static double Pick(Random rng, params double[] options) => options[rng.Next(options.Length)];

  private static int Weighted(Random rng, params (int Value, int Weight)[] options)
  {
    var roll = rng.Next(options.Sum(o => o.Weight));
    foreach (var (value, weight) in options)
      if ((roll -= weight) < 0)
        return value;
    return options[^1].Value;
  }
}
