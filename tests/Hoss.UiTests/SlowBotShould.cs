using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// A bot's move that never reached the page: in a deploy the new server plays the bot while the page still listens to the old one,
/// and the player watched a bot "think" for some 40 seconds. The page now looks for itself once a bot takes too long.
/// </summary>
public sealed class SlowBotShould : UiTest
{
  private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(1);

  private static GameResponse WithBots(GameResponse game, long version) =>
    game with { Version = version, Players = [.. game.Players.Select(p => p.Seat == 0 ? p : p with { Bot = BotLevel.Medium })] };

  /// <summary>Dee, a bot, is to play the trick's last card but one; then it is Ana's turn.</summary>
  private static GameResponse DeesTurn() =>
    WithBots(Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 3, leader: 1, plays: [(1, "QS"), (2, "9S")]), version: 10);

  /// <summary>One card earlier: Cy, a bot too, is to play.</summary>
  private static GameResponse CysTurn() =>
    WithBots(Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 2, leader: 1, plays: [(1, "QS")]), version: 9);

  private static GameResponse DeePlayed() => WithBots(AnasTurnToFollowSpades(), version: 11);

  private int Reads => Api.Requests.Count(r => r.Method == HttpMethod.Get && r.PathAndQuery.StartsWith($"/api/games/{Code}", StringComparison.Ordinal));

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private Task AdvanceAsync(IRenderedComponent<Game> cut, TimeSpan by) => cut.InvokeAsync(() => Clock.Advance(by));

  [Fact]
  public async Task Show_a_bots_move_the_server_never_told_the_page_about()
  {
    var cut = Open(DeesTurn());
    Api.Game = DeePlayed();   // played, and pushed to somebody else's connections

    await AdvanceAsync(cut, BotWatch.Slow - Tick);
    Session.Game!.Version.Should().Be(10, "a bot may take this long");

    await AdvanceAsync(cut, Tick);
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").ClassList.Should().Contain("your-move"));
  }

  [Fact]
  public async Task Keep_looking_while_the_bot_really_is_slow()
  {
    var cut = Open(DeesTurn());
    var reads = Reads;

    await AdvanceAsync(cut, BotWatch.Slow);
    cut.WaitForAssertion(() => Reads.Should().Be(reads + 1));
    await Clock.TimerDueAt(Clock.GetUtcNow() + 2 * BotWatch.Slow);

    Api.Game = DeePlayed();
    await AdvanceAsync(cut, 2 * BotWatch.Slow);

    cut.WaitForAssertion(() => Session.Game!.Version.Should().Be(11));
    Reads.Should().Be(reads + 2);
  }

  [Fact]
  public async Task Catch_up_again_with_the_next_bot_and_leave_the_live_connection_alone()
  {
    var cut = Open(CysTurn());
    Api.Game = DeesTurn();
    await AdvanceAsync(cut, BotWatch.Slow);
    cut.WaitForAssertion(() => Session.Game!.Version.Should().Be(10));

    Api.Game = DeePlayed();   // the page is still connected to the old server, so it misses this one too
    await Clock.TimerDueAt(Clock.GetUtcNow() + BotWatch.Slow);
    await AdvanceAsync(cut, BotWatch.Slow);

    cut.WaitForAssertion(() => Session.Game!.Version.Should().Be(11));
    Hub.Connections.Should().Equal(Code);
    Hub.Disconnected.Should().BeFalse("the old server would take it for the player leaving, and give up their seat");
  }

  [Fact]
  public async Task Look_again_just_as_soon_after_a_read_that_could_not_get_through()
  {
    var cut = Open(DeesTurn());
    Api.Unreachable(HttpMethod.Get, $"/api/games/{Code}");
    var reads = Reads;

    await AdvanceAsync(cut, BotWatch.Slow);
    cut.WaitForAssertion(() => Session.Error.Should().Be(GameSession.Unreachable));
    await Clock.TimerDueAt(Clock.GetUtcNow() + BotWatch.Slow);
    await AdvanceAsync(cut, BotWatch.Slow);

    cut.WaitForAssertion(() => Reads.Should().Be(reads + 2, "the first look learned nothing"));
  }

  [Fact]
  public async Task Leave_a_bot_alone_whose_move_arrived_in_time()
  {
    var cut = Open(DeesTurn());
    Api.Game = DeePlayed();
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => Session.Game!.Version.Should().Be(11));
    var reads = Reads;

    await AdvanceAsync(cut, 10 * BotWatch.Longest);

    Reads.Should().Be(reads, "it is Ana's turn: nothing is read while a person thinks");
  }

  [Fact]
  public async Task Look_no_more_once_the_player_has_left_the_table()
  {
    var cut = Open(DeesTurn());
    var reads = Reads;

    await cut.Instance.DisposeAsync();
    await AdvanceAsync(cut, BotWatch.Slow);

    Reads.Should().Be(reads);
  }
}
