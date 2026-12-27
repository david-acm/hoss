using Alba;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.AddBot;
using Hoss.Features.CreateGame;
using Hoss.Features.JoinGame;
using Hoss.Features.PlayWithBots;
using Hoss.Features.Rematch;
using Hoss.Tables;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Polecat;
using Polecat.Linq;
using Wolverine.Tracking;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

/// <summary>
/// The table limits over HTTP (docs/table-limits.md): new bot tables are turned away first, then new tables with friends;
/// nothing else ever is. The refusal is a 400 with a plain detail, which the iOS builds already out show as it is.
/// </summary>
public class TablesFullShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private static void PostBotTable(Scenario s, bool learn = false) =>
    s.Post.Json(new PlayWithBots("Ana", BotLevel.Easy, Team.NorthSouth, learn)).ToUrl(PlayWithBots.Route);

  private async Task<IScenarioResult> Start(Action<Scenario> post, int status)
  {
    IScenarioResult? result = null;
    await TrackAsync(async () => result = await Host.Scenario(s =>
    {
      post(s);
      s.StatusCodeShouldBe(status);
    }));
    return result!;
  }

  private Task<IScenarioResult> StartBots(int status, bool learn = false) => Start(s => PostBotTable(s, learn), status);

  private Task<IScenarioResult> StartFriends(int status) => Start(s => s.Post.Url("/api/games"), status);

  private async Task<int> GamesStored()
  {
    await using var session = Host.Services.GetRequiredService<IDocumentStore>().QuerySession();
    return await session.Query<HossGame>().CountAsync();
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task Turn_a_new_bot_table_away_towards_friends_while_they_still_get_in(bool learn)
  {
    LimitTables(bots: 1, friends: 2);
    await StartBots(200);

    var refused = await StartBots(400, learn);

    refused.Context.Response.ContentType.Should().StartWith("application/problem+json");
    refused.Context.Response.Headers.RetryAfter.ToString().Should().Be("60");
    var problem = (await refused.ReadAsJsonAsync<ProblemDetails>())!;
    problem.Title.Should().Be(ProblemTitles.BotTablesFull);
    problem.Detail.Should().Be("Bot tables are full right now. You can still play with friends, or try again in a few minutes.");
    await StartFriends(200);   // and it is true
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task Turn_a_new_bot_table_away_in_words_an_older_app_can_show_when_all_are_full(bool learn)
  {
    LimitTables(bots: 1, friends: 1);
    await StartBots(200);

    var refused = await StartBots(400, learn);

    refused.Context.Response.ContentType.Should().StartWith("application/problem+json");
    refused.Context.Response.Headers.RetryAfter.ToString().Should().Be("60");
    var problem = (await refused.ReadAsJsonAsync<ProblemDetails>())!;
    problem.Title.Should().Be(ProblemTitles.TablesFull);
    problem.Detail.Should().Be("All tables are full right now. Please try again in a few minutes.");
    (await GamesStored()).Should().Be(1, "nothing is kept of a table turned away");
  }

  [Fact]
  public async Task Keep_the_last_places_for_tables_with_friends()
  {
    LimitTables(bots: 1, friends: 2);
    await StartBots(200);
    await StartBots(400);

    await StartFriends(200);

    var refused = await StartFriends(400);
    refused.Context.Response.ContentType.Should().StartWith("application/problem+json");
    refused.Context.Response.Headers.RetryAfter.ToString().Should().Be("60");
    var problem = (await refused.ReadAsJsonAsync<ProblemDetails>())!;
    problem.Title.Should().Be(ProblemTitles.TablesFull);
    problem.Detail.Should().Be("All tables are full right now. Please try again in a few minutes.");
    (await GamesStored()).Should().Be(2, "nothing is kept of a table turned away");
  }

  [Fact]
  public async Task Turn_nobody_away_while_no_limit_is_set()
  {
    foreach (var _ in Enumerable.Range(0, 5))
    {
      await StartBots(200);
      await StartFriends(200);
    }
  }

  [Fact]
  public async Task Never_turn_away_a_table_that_is_already_there()
  {
    var lobby = await Host.CreateGameAsync();
    var ana = await Host.JoinAsync(lobby, "Ana", Team.NorthSouth);
    LimitTables(bots: 1, friends: 1);
    await StartFriends(400);

    await Host.JoinAsync(lobby, "Bo", Team.EastWest);
    await Host.AddBotAsync(lobby, ana.PlayerId, Team.NorthSouth, BotLevel.Easy);
    await Host.AddBotAsync(lobby, ana.PlayerId, Team.EastWest, BotLevel.Easy);
    foreach (var player in new[] { 1, 2 })
      await Start(s => s.Post.Url($"/api/games/{lobby}/players/{player}/ready"), 200);   // and the bots play on
    await Start(s => s.Post.Url($"/api/games/{lobby}/players/2/leave"), 200);
    await Start(s => s.Post.Json(new { seat = 1, level = "Easy" }).ToUrl($"/api/games/{lobby}/players/1/replace-with-bot"), 200);
    await Start(s => s.Post.Url($"/api/games/{lobby}/players/2/return"), 200);
  }

  [Fact]
  public async Task Never_turn_a_rematch_away()
  {
    var game = await Host.CreateGameAsync();
    await Host.JoinAsync(game, "Ana", Team.NorthSouth);
    await using (var session = Host.Services.GetRequiredService<IDocumentStore>().LightweightSession())
    {
      session.Events.Append(GameId.StreamKeyFor(game), new V1.GameWon(Team.NorthSouth));
      await session.SaveChangesAsync();
    }
    await StartFriends(200);
    LimitTables(bots: 1, friends: 1);
    await StartFriends(400);

    var rematch = await Start(s => s.Post.Url($"/api/games/{game}/players/1/rematch"), 200);

    (await rematch.ReadAsJsonAsync<RematchResponse>())!.RematchGameId.Should().NotBe(game);
  }

  [Fact]
  public async Task Let_a_new_table_in_again_once_one_goes_quiet_or_the_limit_is_cleared()
  {
    LimitTables(bots: 1, friends: 1);
    await StartBots(200);
    await StartBots(400);

    TablesClock.Advance(TablesInPlay.IdleAfter);
    await StartBots(200);
    await StartBots(400);

    LimitTables(null, null);
    await StartBots(200);
  }

  [Fact]
  public async Task Hold_the_limit_when_many_start_at_the_same_moment()
  {
    LimitTables(bots: 4, friends: 6);
    var statuses = new int[24];

    await TrackAsync(() => Task.WhenAll(Enumerable.Range(0, statuses.Length).Select(async i =>
    {
      var result = await Host.Scenario(s =>
      {
        if (i % 2 == 0)
          PostBotTable(s);
        else
          s.Post.Url("/api/games");
        s.IgnoreStatusCode();
      });
      statuses[i] = result.Context.Response.StatusCode;
    })));

    statuses.Should().OnlyContain(status => status == 200 || status == 400);
    statuses.Count(status => status == 200).Should().Be(6, "the friends limit is all the tables there may be");
    statuses.Where((_, i) => i % 2 == 0).Count(status => status == 200).Should().BeLessThanOrEqualTo(4);
    (await GamesStored()).Should().Be(6);
  }

  [Fact]
  public async Task Not_let_a_name_that_is_turned_down_take_a_place()
  {
    LimitTables(bots: 1, friends: 1);
    await Start(s => s.Post.Json(new PlayWithBots(" ", BotLevel.Easy, Team.NorthSouth)).ToUrl(PlayWithBots.Route), 400);

    await StartBots(200);
  }

  [Fact]
  public Task Log_one_line_with_the_kind_the_case_and_the_limits_only() => LogsOneLine(friends: 2, friendsLetIn: true);

  [Fact]
  public Task Log_that_friends_are_turned_away_too_when_all_are_full() => LogsOneLine(friends: 1, friendsLetIn: false);

  private async Task LogsOneLine(int friends, bool friendsLetIn)
  {
    LimitTables(bots: 1, friends);
    await StartBots(200);
    await StartBots(400);

    var line = Logs.For<TablesFull>().Should().ContainSingle().Subject;
    line.Level.Should().Be(LogLevel.Information);
    line.Properties.Where(p => p.Key != "{OriginalFormat}").Should().BeEquivalentTo(new Dictionary<string, object?>
    {
      ["Kind"] = TableKind.Bots, ["FriendsLetIn"] = friendsLetIn, ["BotLimit"] = 1, ["FriendLimit"] = friends,
    });
  }

  private TablesRestore RestoreInto(TablesInPlay tables, string? friends = "35") => new(
    Host.Services.GetRequiredService<IDocumentStore>(), tables,
    new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { [TableLimits.FriendsKey] = friends }).Build(),
    Host.Services.GetRequiredService<ILogger<TablesRestore>>());

  [Fact]
  public async Task Count_the_stored_tables_after_a_restart()
  {
    await StartBots(200);
    await StartFriends(200);
    var restarted = new TablesInPlay(TimeProvider.System);

    await RestoreInto(restarted).StartAsync(default);

    restarted.Count.Should().Be(2);
  }

  [Fact]
  public async Task Leave_stored_tables_that_went_quiet_long_ago_out_after_a_restart()
  {
    await StartFriends(200);
    var later = new FakeClock();
    later.Advance(TimeSpan.FromDays(3650));
    var restarted = new TablesInPlay(later);

    await RestoreInto(restarted).StartAsync(default);

    restarted.Count.Should().Be(0);
  }

  [Fact]
  public async Task Read_no_games_at_the_start_while_no_limit_is_set()
  {
    await StartFriends(200);
    var restarted = new TablesInPlay(TimeProvider.System);

    await RestoreInto(restarted, friends: null).StartAsync(default);

    restarted.Count.Should().Be(0);
  }

  [Fact]
  public async Task Start_all_the_same_when_the_stored_tables_cannot_be_read()
  {
    using var unreachable = DocumentStore.For("Server=127.0.0.1,1;Database=none;User Id=x;Password=x;Connect Timeout=1;ConnectRetryCount=0;TrustServerCertificate=True");
    var restarted = new TablesInPlay(TimeProvider.System);

    await new TablesRestore(unreachable, restarted, Host.Services.GetRequiredService<IConfiguration>(),
      Host.Services.GetRequiredService<ILogger<TablesRestore>>()).StartAsync(default);
    Logs.For<TablesRestore>().Should().BeEmpty("no limit is set, so nothing is read");

    LimitTables(bots: 1, friends: 1);
    await new TablesRestore(unreachable, restarted, Host.Services.GetRequiredService<IConfiguration>(),
      Host.Services.GetRequiredService<ILogger<TablesRestore>>()).StartAsync(default);

    restarted.Count.Should().Be(0);
    Logs.For<TablesRestore>().Should().Contain(line => line.Level == LogLevel.Warning && $"{line.Properties["{OriginalFormat}"]}".StartsWith("The tables in play could not be counted"));
  }

  [Fact]
  public async Task Say_which_limits_are_in_force_and_what_is_wrong_with_them()
  {
    await RestoreInto(new TablesInPlay(TimeProvider.System), friends: "lots").StartAsync(default);

    var line = Logs.For<TablesRestore>().Should().ContainSingle().Subject;
    line.Level.Should().Be(LogLevel.Warning);
    line.Properties.Should().Contain("FriendLimit", 0);
    line.Properties["Problem"].Should().BeOfType<string>().Which.Should().Contain(TableLimits.FriendsKey);
  }
}
