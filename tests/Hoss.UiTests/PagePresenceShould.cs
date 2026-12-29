using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// A seated player's page tells the hub whether it is on screen (docs/away.md), on the table and in the lobby; a watcher's page says
/// nothing. When the browser says so is hoss-presence.js's (tests/Hoss.JsTests); what the server makes of it, the hub's.
/// </summary>
public sealed class PagePresenceShould : UiTest
{
  private const string Script = "./_content/Hoss.Ui/hoss-presence.js";

  private static Task Say(IRenderedComponent<IComponent> cut, bool shown) =>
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
  public async Task GoOnWithoutAWordWhenTheScriptCannotRun()
  {
    var browser = new Browser(failsAt: "watch", new JSException("no script"));
    Services.AddSingleton<IJSRuntime>(browser);

    var cut = Render<PagePresence>(p => p.Add(c => c.GameId, Code).Add(c => c.PlayerId, 1));

    cut.WaitForAssertion(() => browser.Asked.Should().Equal("import", "watch"));
    Hub.PagesShown.Should().BeEmpty("a page nobody watches is never counted as gone");
    await cut.Instance.DisposeAsync();
    browser.Asked.Should().NotContain("stop", "nothing was started");
  }

  [Fact]
  public async Task StopWatchingWithThePageAndNotMindABrowserThatIsGone()
  {
    var browser = new Browser(failsAt: "stop", new JSDisconnectedException("gone"));
    Services.AddSingleton<IJSRuntime>(browser);
    var cut = Render<PagePresence>(p => p.Add(c => c.GameId, Code).Add(c => c.PlayerId, 1));
    cut.WaitForAssertion(() => browser.Asked.Should().Equal("import", "watch"));

    var failed = await Record.ExceptionAsync(async () => await cut.Instance.DisposeAsync());

    failed.Should().BeNull();
    browser.Asked.Should().Equal("import", "watch", "stop");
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

  /// <summary>A browser whose script does everything asked of it, up to one call that fails.</summary>
  private sealed class Browser(string failsAt, Exception failure) : IJSRuntime, IJSObjectReference
  {
    public List<string> Asked { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
      Asked.Add(identifier);
      if (identifier == failsAt)
        return ValueTask.FromException<TValue>(failure);
      return ValueTask.FromResult(this is TValue script ? script : default!);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
  }
}
