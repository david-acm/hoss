using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The screen stays on during a seated player's game (docs/away.md): the browser is asked, or in the iOS app the app. How long, and
/// what a browser does that can't, is hoss-awake.js's (tests/Hoss.JsTests).
/// </summary>
public sealed class ScreenAwakeShould : UiTest
{
  private readonly List<bool> _app = [];

  private bool KeptOn(GameResponse game, string query)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play{query}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForElement("[data-testid=game]");
    return cut.FindComponent<ScreenAwake>().Instance.Active;
  }

  [Fact]
  public void Keep_it_on_for_a_seated_player_while_the_game_is_in_play()
  {
    KeptOn(AnasTurnToFollowSpades(), "?playerId=1").Should().BeTrue();
  }

  [Fact]
  public void Not_keep_it_on_for_a_watcher()
  {
    KeptOn(AnasTurnToFollowSpades(), "").Should().BeFalse();
  }

  [Fact]
  public void Not_keep_it_on_once_the_game_is_won()
  {
    KeptOn(Won(), "?playerId=1").Should().BeFalse();
  }

  [Fact]
  public void Not_keep_it_on_for_a_player_who_left()
  {
    var game = AnasTurnToFollowSpades();
    KeptOn(game with { Players = [.. game.Players.Select(p => p.PlayerId == 1 ? p with { Left = true } : p)] }, "?playerId=1").Should().BeFalse();
  }

  [Fact]
  public async Task Ask_the_browser_and_let_go_at_the_end()
  {
    var browser = new Browser();
    var cut = Awake(browser);
    cut.WaitForAssertion(() => browser.Asked.Should().Equal("import", "keepOn"));

    cut.Render(p => p.Add(c => c.Active, false));
    cut.WaitForAssertion(() => browser.Asked.Should().Equal("import", "keepOn", "stop"));
    cut.Render(p => p.Add(c => c.Active, true));
    cut.WaitForAssertion(() => browser.Asked.Should().Equal("import", "keepOn", "stop", "keepOn"));

    await cut.Instance.DisposeAsync();
    browser.Asked.Should().HaveCount(5).And.EndWith("stop");
  }

  [Fact]
  public async Task Ask_the_app_and_let_go_when_the_page_leaves()
  {
    Services.AddSingleton(new ScreenLock(_app.Add));
    var cut = Awake(new Browser());

    cut.Instance.HoldScreen(true);
    cut.Instance.HoldScreen(true);
    _app.Should().Equal(true);
    cut.Instance.HoldScreen(false);   // nobody touched the phone for long
    cut.Instance.HoldScreen(true);
    _app.Should().Equal(true, false, true);

    await cut.Instance.DisposeAsync();
    cut.Instance.HoldScreen(true);
    _app.Should().Equal(true, false, true, false);
  }

  [Fact]
  public async Task Play_on_in_a_browser_that_fails()
  {
    var browser = new Browser { Fails = "keepOn" };
    var cut = Awake(browser);
    cut.WaitForAssertion(() => browser.Asked.Should().Equal("import", "keepOn"));

    cut.Render(p => p.Add(c => c.Active, true));
    browser.Asked.Should().HaveCount(2, "it is not asked again at every render");
    (await Record.ExceptionAsync(async () => await cut.Instance.DisposeAsync())).Should().BeNull();
  }

  [Fact]
  public void Hold_the_apps_screen_until_the_last_table_lets_go()
  {
    var screen = new ScreenLock(_app.Add);

    screen.Hold();
    screen.Hold();
    screen.Release();
    _app.Should().Equal(true);
    screen.Release();

    _app.Should().Equal(true, false);
  }

  private IRenderedComponent<ScreenAwake> Awake(Browser browser)
  {
    Services.AddSingleton<IJSRuntime>(browser);
    return Render<ScreenAwake>(p => p.Add(c => c.Active, true));
  }

  /// <summary>A browser that notes what is asked of it, and does it, up to one call that fails.</summary>
  private sealed class Browser : IJSRuntime, IJSObjectReference
  {
    public string? Fails { get; init; }

    public List<string> Asked { get; } = [];

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
    {
      Asked.Add(identifier);
      if (identifier == Fails)
        return ValueTask.FromException<TValue>(new JSException("refused"));
      return ValueTask.FromResult(this is TValue script ? script : default!);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
  }
}
