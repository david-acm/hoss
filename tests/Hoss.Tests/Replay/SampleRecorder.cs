using Hoss.Domain;
using Hoss.Features.FeedbackInbox;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Replay;

/// <summary>
/// Plays made-up games with the code as it is now and writes down what the store would keep of them. The players choose at
/// random among the legal moves, from a seed, so the rare paths come up often; of <see cref="Seeds"/> tables it keeps the
/// shortest that has them all.
/// </summary>
public sealed class SampleRecorder(string release, string commit)
{
  private const int Seeds = 12_000;

  private static readonly DateTimeOffset SubmittedAt = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);

  /// <summary>The samples of this version, by name.</summary>
  public IEnumerable<(string Name, StoredSample Sample)> Record()
  {
    foreach (var category in Enum.GetValues<FeedbackCategory>())
      if (SampleMoves.Feedback(new Guid((int)category + 1, 0, 0, new byte[8]), SubmittedAt, category) is var (submitted, note))
        yield return ($"feedback-{category.ToString().ToLowerInvariant()}", Sample<FeedbackNote>(note.Id, [[(submitted, note)]]));

    yield return ("stopped-at-a-hoss", Game(Shortest(new GameId(100_004), BotLevel.Medium,
      until: table => table.Game.HandNumber > 1 && SampleMoves.AnsweringAHoss(table.Game) && table.TimeRanOut == SampleMoves.HasATimeToAnswer,
      has: _ => true)));
    yield return ("stopped-in-a-trick", Game(Shortest(new GameId(100_003), BotLevel.Easy,
      until: table => table.Game is { Stage: GameStage.Playing, HandNumber: > 1, TrickPlays.Count: 2 } && (table.SomeoneWaits || !SampleMoves.CanLeave),
      has: _ => true)));

    var whole = Shortest(new GameId(100_001), BotLevel.Hard, until: _ => false, has: table =>
      table.Game.Stage == GameStage.Finished && SampleMoves.IsPerson(table.Game.Players[0])   // who starts the rematch
      && SampleMoves.RareEvents.All(type => table.Events.Any(e => e.GetType() == type))
      && Enum.GetValues<PartnerCardRequest>().All(request => table.Events.OfType<V1.PartnerCardAsked>().Any(e => e.Request == request))
      && new[] { Bid.Hoss, Bid.DoubleHoss }.All(bid => table.Events.OfType<V1.BiddingWon>().Any(e => e.Bid == bid)));
    var next = new GameId(100_002);
    var finished = whole.Game;
    if (whole.Do(SampleMoves.Rematch(finished, new PlayerId(1), next)))
      yield return ("rematch-lobby", Game(Table.Of(next, SampleMoves.RematchGame(finished, next)).With(t => SampleMoves.Ready(t.Game, new PlayerId(1)))));
    yield return ("whole-game", Game(whole));
  }

  private StoredSample Game(Table table) => Sample<HossGame>(table.Game.Id, table.Saves);

  private StoredSample Sample<TDocument>(string stream, IReadOnlyList<IReadOnlyList<(object Event, TDocument After)>> saves) where TDocument : class
  {
    var store = HossStore.Instance;
    var names = saves.SelectMany(save => save).Select(e => store.NamesOf(e.Event.GetType())).Distinct();
    return new StoredSample(release, commit, stream, store.QueryFor<TDocument>(), names.ToDictionary(n => n.Alias, n => n.DotNetType),
      [.. saves.SelectMany((save, i) => save.Select(e =>
        new StoredEvent(i + 1, store.NamesOf(e.Event.GetType()).Alias, store.Write(e.Event), store.WriteObject(e.After))))]);
  }

  /// <summary>The shortest of the seeded tables that ends (won, or stopped by <paramref name="until"/>) with what is asked for.</summary>
  private static Table Shortest(GameId code, BotLevel level, Func<Table, bool> until, Func<Table, bool> has)
  {
    var shortest = 1000;   // events; a table that grows past the shortest so far is given up
    var found = Enumerable.Range(0, Seeds).AsParallel().Select(seed =>
    {
      if (Play(code, level, new Random(seed), until, () => Volatile.Read(ref shortest)) is not { } table || !has(table))
        return (Seed: seed, Table: null);
      for (var best = shortest; table.Game.Version < best;)
        best = Interlocked.CompareExchange(ref shortest, (int)table.Game.Version, best);
      return (Seed: seed, Table: (Table?)table);
    }).Where(played => played.Table is not null).ToList();
    return found.OrderBy(played => played.Table!.Game.Version).ThenBy(played => played.Seed).FirstOrDefault().Table
      ?? throw new InvalidOperationException($"None of {Seeds} tables had everything a sample needs.");
  }

  private static Table? Play(GameId code, BotLevel level, Random dice, Func<Table, bool> until, Func<int> longest)
  {
    var table = Table.Of(code, SampleMoves.Create(code));
    table.With(t => SampleMoves.Join(t.Game, "Ann", Team.NorthSouth)).With(t => SampleMoves.Join(t.Game, "Zo\u00eb", Team.EastWest))
      .With(t => SampleMoves.Join(t.Game, "Cid", Team.NorthSouth)).With(t => SampleMoves.AddBot(t.Game, new PlayerId(1), Team.EastWest, level));
    foreach (var player in table.Game.Players.Where(p => !p.Ready))
      table.With(t => SampleMoves.Ready(t.Game, player.Id));

    while (table.Game.Version <= longest())
    {
      if (table.Game.Stage == GameStage.Finished || until(table))
        return table;
      table.Move(dice);
    }

    return null;
  }

  /// <summary>A game as its moves are saved, with the snapshot after each event.</summary>
  private sealed class Table
  {
    private readonly List<IReadOnlyList<(object Event, HossGame After)>> _saves = [];

    public IReadOnlyList<IReadOnlyList<(object Event, HossGame After)>> Saves => _saves;

    public HossGame Game => _saves[^1][^1].After;

    public IEnumerable<object> Events => _saves.SelectMany(save => save.Select(e => e.Event));

    public bool SomeoneWaits => Game.Players.Any(SampleMoves.IsWaiting);

    /// <summary>The time to answer a Hoss ran out in this game.</summary>
    public bool TimeRanOut { get; private set; }

    public static Table Of(GameId code, IReadOnlyList<object> opening)
    {
      var table = new Table();
      table.Do(opening).Should().BeTrue($"game {code} opens");
      return table;
    }

    public Table With(Func<Table, IReadOnlyList<object>> move)
    {
      Do(move(this)).Should().BeTrue("a scripted move is legal");
      return this;
    }

    /// <summary>Saves the move's events; false, and nothing saved, when the rules refuse it or it has none.</summary>
    public bool Do(IReadOnlyList<object> events)
    {
      if (events.Count == 0 || events.OfType<IHossError>().Any())
        return false;

      var game = _saves.Count == 0 ? null : Game;
      var save = new List<(object, HossGame)>();
      foreach (var e in events)
      {
        game = HossGame.Fold(game, [e]) with { Version = (game?.Version ?? 0) + 1 };   // the store stamps the stream's version
        save.Add((e, game));
      }

      _saves.Add(save);
      return true;
    }

    /// <summary>One thing happens: someone leaves, comes back or is stood in for, time runs out, or a seat moves.</summary>
    public void Move(Random dice)
    {
      var people = Game.Players.Where(SampleMoves.IsPerson).ToArray();
      var away = Game.Players.Where(p => !SampleMoves.IsPerson(p) && p.Id.Value <= 3).ToArray();
      if (away.Length > 0 && dice.Next(12) == 0 && Do(SampleMoves.Return(Game, dice.GetItems(away, 1)[0].Id)))
        return;
      if (away.Length > 0 && dice.Next(6) == 0 && Do(SampleMoves.StandIn(Game, people[0].Id, dice.GetItems(away, 1)[0].Seat, BotLevel.Medium)))
        return;
      if (people.Length > 1 && dice.Next(60) == 0 && Do(SampleMoves.Leave(Game, dice.GetItems(people, 1)[0].Id)))
        return;
      if (SampleMoves.AnsweringAHoss(Game) && dice.Next(8) == 0 && Do(SampleMoves.TimeUp(Game)))
      {
        TimeRanOut = true;
        return;
      }

      var seats = SampleMoves.ToMove(Game).ToArray();
      dice.Shuffle(seats);
      foreach (var player in seats.Select(seat => Game.Players.Single(p => p.Seat == seat)).Where(p => !SampleMoves.IsWaiting(p)))
        if (SampleMoves.Moves(Game, player, dice).Any(move => Do(move())))
          return;
    }
  }
}
