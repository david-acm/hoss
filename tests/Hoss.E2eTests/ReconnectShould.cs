using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// A dropped Blazor circuit (a phone that slept, a deploy that replaced the server) in a real browser: a reload
/// brings the player back to the same seat with the same cards, a dropped connection shows the themed
/// reconnect banner until the circuit is back, and the banner never makes the table scroll.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ReconnectShould(HossAppFixture app)
{
  // The deal is seeded (#122), but the bots choose by the game's random code, so the first move can be a bid, a card, or
  // the card a bot partner who went Hoss asked for: any of the player's own-move banners.
  private static readonly Regex MyTurn = new("^(YOUR BID|PICK A CARD TO PLAY|GIVE A CARD TO .+)$");

  private const string HandCards = "[data-testid=hand] .playing-card[data-testid^=card-]";

  [Fact]
  public async Task BringAPlayerWhoReloadsMidHandBackToTheSameSeatWithTheSameCards()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();   // the browser's own "leave site?" prompt
    var (table, cards) = await SitAtATableOfBotsAsync(page);

    await page.ReloadAsync();

    await Assertions.Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(table) + "$"));
    await Assertions.Expect(page.Locator(HandCards)).ToHaveCountAsync(6, new() { Timeout = 15_000 });
    (await CardsInHandAsync(page)).Should().Equal(cards);
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn);
    await context.DisposeAsync();
  }

  public static TheoryData<int> Repeated() => [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];

  [Theory]
  [MemberData(nameof(Repeated))]
  public async Task ShowTheReconnectBannerWhileTheConnectionIsDownAndCarryOnOnceItIsBack(int run)
  {
    _ = run;
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    // Keep every WebSocket the page opens, so the test can drop Blazor's as a sleeping phone would.
    await context.AddInitScriptAsync("""
      (() => {
        const Native = window.WebSocket;
        window.__hossSockets = [];
        window.WebSocket = function (...args) { const s = new Native(...args); window.__hossSockets.push(s); return s; };
        window.WebSocket.prototype = Native.prototype;
        Object.assign(window.WebSocket, { CONNECTING: 0, OPEN: 1, CLOSING: 2, CLOSED: 3 });
      })();
      """);
    var page = await context.NewPageAsync();
    var (_, cards) = await SitAtATableOfBotsAsync(page);
    await page.EvaluateAsync("""
      () => {
        const modal = document.getElementById('components-reconnect-modal');
        window.__hossReconnectShown = false;
        new MutationObserver(() => { if (modal.open) window.__hossReconnectShown = true; })
          .observe(modal, { attributes: true });
      }
      """);

    await page.EvaluateAsync("() => window.__hossSockets.forEach(s => s.close())");

    await page.WaitForFunctionAsync("() => window.__hossReconnectShown === true", null, new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("#components-reconnect-modal")).Not.ToBeVisibleAsync(new() { Timeout = 30_000 });
    (await CardsInHandAsync(page)).Should().Equal(cards);
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn);
    await context.DisposeAsync();
  }

  [Theory]
  [InlineData("wood", "reconnecting", "09a-reconnecting-wood")]
  [InlineData("neon", "reconnecting", "09b-reconnecting-neon")]
  [InlineData("wood", "failed", "09c-reconnect-failed-wood")]
  [InlineData("neon", "failed", "09d-reconnect-failed-neon")]
  public async Task DrawTheReconnectBannerOverTheTableWithoutScrolling(string theme, string state, string step)
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    var (table, _) = await SitAtATableOfBotsAsync(page);
    await context.DisposeAsync();

    // What Blazor does on a dropped circuit: a class on the modal and the state-changed event.
    var (cssClass, message) = state == "failed"
      ? ("components-reconnect-failed", "[data-testid=reconnect-failed]")
      : ("components-reconnect-show", "[data-testid=reconnecting]");
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, step, table, async p =>
    {
      await Assertions.Expect(p.Locator(HandCards)).ToHaveCountAsync(6, new() { Timeout = 15_000 });
      await p.EvaluateAsync($$"""
        () => {
          const modal = document.getElementById('components-reconnect-modal');
          modal.classList.add('components-reconnect-show');
          modal.dispatchEvent(new CustomEvent('components-reconnect-state-changed', { detail: { state: 'show' } }));
          modal.classList.replace('components-reconnect-show', '{{cssClass}}');
        }
        """);
      await Assertions.Expect(p.Locator(message)).ToBeVisibleAsync();
    }, theme);
  }

  private static async Task<(string Table, string[] Cards)> SitAtATableOfBotsAsync(IPage page)
  {
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"), new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn, new() { Timeout = 30_000 });
    await Assertions.Expect(page.Locator(HandCards)).ToHaveCountAsync(6);
    await SeatBook.LearnAsync(page);   // so a fresh browser opening this table (Screens) holds the seat's token
    return (new Uri(page.Url).PathAndQuery, await CardsInHandAsync(page));
  }

  private static async Task<string[]> CardsInHandAsync(IPage page) =>
    [.. (await page.Locator(HandCards).EvaluateAllAsync<string[]>("cards => cards.map(c => c.dataset.testid)")).Order()];
}
