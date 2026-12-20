using System.Net;
using System.Text.Json;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Layout;

/// <summary>
/// The friendly fallback of the connection status (issue 332): a tap that races a sudden drop, or a call the network
/// lets hang until HttpClient gives up (a timeout, a <see cref="TaskCanceledException"/>), says the same friendly
/// connection message as an unreachable server, never stops the page with a raw error.
/// </summary>
public sealed class ConnectionFallbackShould : UiTest
{
  [Fact]
  public async Task SayTheServerCannotBeReachedWhenCreatingAGameTimesOut()
  {
    Api.TimesOut(HttpMethod.Post, "/api/games");
    Session.Name = "Alice";

    var id = await Session.PlayWithFriendsAsync();

    id.Should().BeNull();
    Session.Error.Should().Be(GameSession.Unreachable);
  }

  [Fact]
  public async Task SayTheConnectionDroppedWhenAMoveTimesOut()
  {
    Api.Game = Game(7, Player(1, "Alice", 0), Player(2, "Bo", 1), Player(3, "Cy", 2), Player(4, "Di", 3));
    await Session.LoadAsync(7, 1);
    Api.TimesOut(HttpMethod.Post, "/api/games/7/players/1/ready");

    var acted = () => Session.ReadyAsync();

    await acted.Should().NotThrowAsync();
    Session.Error.Should().Be(GameSession.AnswerLost);
  }

  [Fact]
  public async Task KeepTheTableShownWhenAReReadTimesOut()
  {
    Api.Game = Game(7, Player(1, "Alice", 0), Player(2, "Bo", 1), Player(3, "Cy", 2), Player(4, "Di", 3));
    await Session.LoadAsync(7, 1);
    Api.TimesOut(HttpMethod.Get, "/api/games/7");

    var acted = () => Session.RefreshAsync();

    await acted.Should().NotThrowAsync();
    Session.Game.Should().NotBeNull();
    Session.Error.Should().Be(GameSession.Unreachable);
  }

  [Fact]
  public async Task SayTheServerCannotBeReachedWhenACodeLookupTimesOut()
  {
    Api.TimesOut(HttpMethod.Get, "/api/games/123456");

    (await Session.GameExistsAsync(123456)).Should().BeNull();
  }
}
