using System.Globalization;
using System.Reflection;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.Tests.Features.GetGame;

/// <summary>
/// Tonight's series read back along the stored rematch links: which screens read it, and the walk from a game to the
/// games before it. The store is a fake that answers the one query the walk makes (the snapshot whose rematchGameId is
/// the game in hand), as the SQL does; GetGameShould covers the real query on SQL Server.
/// </summary>
public class RematchChainShould
{
  [Fact]
  public void Read_the_series_only_for_the_lobby_and_the_game_won_screen() =>
    Enum.GetValues<GameStage>().Where(stage => RematchChain.Shown(Game(1) with { Stage = stage }))
      .Should().Equal(GameStage.Lobby, GameStage.Finished);

  [Fact]
  public async Task Find_nothing_before_a_game_that_is_not_a_rematch()
  {
    var store = new Snapshots(Game(1));

    (await RematchChain.EarlierAsync(store.Session, Game(1), CancellationToken.None)).Should().BeEmpty();
    store.Asked.Should().Equal("1");
  }

  [Fact]
  public async Task Walk_back_to_the_first_game_of_the_night_and_list_the_games_oldest_first()
  {
    var store = new Snapshots(Game(1, rematch: 2), Game(2, rematch: 3), Game(3));

    var earlier = await RematchChain.EarlierAsync(store.Session, Game(3), CancellationToken.None);

    earlier.Select(g => g.GameId.Value).Should().Equal(1, 2);
    store.Asked.Should().Equal("3", "2", "1");
  }

  [Fact]
  public async Task Stop_the_walk_at_the_series_bound()
  {
    var chain = Enumerable.Range(1, RematchChain.MaxGames + 5).Select(n => Game(n, rematch: n + 1)).ToArray();
    var last = Game(RematchChain.MaxGames + 6);

    var earlier = await RematchChain.EarlierAsync(new Snapshots(chain).Session, last, CancellationToken.None);

    earlier.Should().HaveCount(RematchChain.MaxGames - 1, "with this one, the series holds at most MaxGames games");
    earlier[^1].GameId.Value.Should().Be(RematchChain.MaxGames + 5);
  }

  private static HossGame Game(int code, int? rematch = null) =>
    HossGame.Fold(null, rematch is { } next
      ? [new V1.GameCreated(new GameId(code)), new V1.RematchStarted(new GameId(next))]
      : [new V1.GameCreated(new GameId(code))]);

  /// <summary>The stored snapshots, answering the walk's query by the game code it passes.</summary>
  private sealed class Snapshots
  {
    private readonly HossGame[] _games;

    public Snapshots(params HossGame[] games)
    {
      _games = games;
      var sql = DispatchProxy.Create<IAdvancedSql, Proxy>();
      ((Proxy)sql).Answer = (method, args) => method.Name == nameof(IAdvancedSql.QueryAsync) ? Query((string)((object[])args[2]!)[0]) : null;
      var session = DispatchProxy.Create<IQuerySession, Proxy>();
      ((Proxy)session).Answer = (method, _) => method.Name == "get_" + nameof(IQuerySession.AdvancedSql) ? sql : null;
      Session = session;
    }

    public IQuerySession Session { get; }

    public List<string> Asked { get; } = [];

    private Task<IReadOnlyList<HossGame>> Query(string code)
    {
      Asked.Add(code);
      IReadOnlyList<HossGame> found =
        [.. _games.Where(g => g.RematchGameId is { } next && next.Value.ToString(CultureInfo.InvariantCulture) == code).Take(1)];
      return Task.FromResult(found);
    }
  }

  public class Proxy : DispatchProxy
  {
    public Func<MethodInfo, object?[], object?> Answer { get; set; } = (_, _) => null;

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
      Answer(targetMethod!, args ?? []) ?? throw new NotSupportedException($"{targetMethod!.Name} is not part of the walk.");
  }
}
