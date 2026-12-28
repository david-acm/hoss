using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// A seated player's page tells the hub whether it is on screen (docs/away.md), on the table and in the lobby; a watcher's page says
/// nothing. When the browser says so is hoss-presence.js's (tests/Hoss.JsTests); what the server makes of it, the hub's.
/// </summary>
public sealed class PagePresenceShould : UiTest
{
  private const string Script = "./_content/Hoss.Ui/hoss-presence.js";

  private static Task Say<TPage>(IRenderedComponent<TPage> cut, bool shown) where TPage : Microsoft.AspNetCore.Components.IComponent =>
    cut.InvokeAsync(() => cut.FindComponent<PagePresence>().Instance.OnPageShown(shown));

  private IRenderedComponent<Game> Table(string query)
  {
    Api.Game = AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play{query}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForElement("[data-testid=status]");
    return cut;
  }

  [Fact]
  public async Task SayForTheSeatWhetherTheTableIsOnScreen()
  {
    var cut = Table("?playerId=1");

    await Say(cut, true);
    await Say(cut, false);

    Hub.PagesShown.Select(said => (said.GameId, said.PlayerId, said.Shown)).Should().Equal((Code, 1, true), (Code, 1, false));
  }

  [Fact]
  public void WatchTheBrowserPage()
  {
    var script = JSInterop.SetupModule(Script);

    var cut = Table("?playerId=1");

    cut.WaitForAssertion(() => script.VerifyInvoke("watch"));
  }

  [Fact]
  public void SayNothingForAWatcher() =>
    Table("").FindComponents<PagePresence>().Should().BeEmpty("a watcher has no seat to lose");

  [Fact]
  public async Task SayForTheSeatInTheLobby()
  {
    Api.Game = Game(Code, Player(1, "Ana", 0));
    Navigation.NavigateTo($"/games/{Code}?playerId=1");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    cut.WaitForElement("[data-testid=ready]");

    await Say(cut, false);

    Hub.PagesShown.Should().ContainSingle().Which.Should().Match<(int GameId, int PlayerId, string? Token, bool Shown)>(
      said => said.GameId == Code && said.PlayerId == 1 && !said.Shown);
  }

  [Fact]
  public async Task SayItAgainForAnotherSeatOnTheSamePage()
  {
    var cut = Render<PagePresence>(p => p.Add(c => c.GameId, Code).Add(c => c.PlayerId, 1).Add(c => c.Token, "one"));
    Hub.PagesShown.Should().BeEmpty("the browser has not said anything yet");
    await cut.InvokeAsync(() => cut.Instance.OnPageShown(true));

    cut.Render(p => p.Add(c => c.PlayerId, 1).Add(c => c.Token, "one"));
    Hub.PagesShown.Should().ContainSingle("nothing changed");
    cut.Render(p => p.Add(c => c.GameId, Code + 1).Add(c => c.PlayerId, 2).Add(c => c.Token, "two"));

    Hub.PagesShown.Should().Equal((Code, 1, "one", true), (Code + 1, 2, "two", true));
  }
}
