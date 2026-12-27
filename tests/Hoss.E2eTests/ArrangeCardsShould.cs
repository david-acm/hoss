using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;

namespace Hoss.E2eTests;

/// <summary>
/// Arranging your cards in a real browser (#498): dragged with a mouse and with a finger, a card goes where it is dropped and
/// nothing is played; a tap still plays; your order holds as trump is named and a card leaves, until RESET or the next page
/// load. RESET fits the status line on the narrowest phones, in both languages and themes, and nothing ever scrolls.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ArrangeCardsShould(HossAppFixture app)
{
  [Fact]
  public async Task MoveACardWithTheMouseWhileOthersBidAndPutItBackWithReset()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    var waiting = ids[((await GameAsync(api, code)).CurrentSeat!.Value + 2) % 4];
    var page = await OpenAsync($"/games/{code}/play?playerId={waiting}", 1280, 800, touch: false);
    var automatic = await OrderAsync(page);
    await Assertions.Expect(Reset(page)).ToHaveCountAsync(0);

    var (from, to) = (await CentreAsync(page, automatic[0]), await CentreAsync(page, automatic[3]));
    await page.Mouse.MoveAsync(from.X, from.Y);
    await page.Mouse.DownAsync();
    await page.Mouse.MoveAsync(to.X, to.Y - 30, new() { Steps = 12 });
    await Assertions.Expect(page.Locator("[data-testid=hand-slot]")).ToBeVisibleAsync();
    await NeverScrollsAsync(page, 1280, 800);
    await page.Mouse.UpAsync();

    await ExpectOrderAsync(page, [automatic[1], automatic[2], automatic[3], automatic[0], automatic[4], automatic[5]]);
    await Assertions.Expect(page.Locator("[data-testid=hand-slot]")).ToBeHiddenAsync();
    await ShootAsync(page, "64-arranged-bidding-large", 1280, 800);
    await ResetFitsAsync(page);

    await Reset(page).ClickAsync();
    await ExpectOrderAsync(page, automatic);
    await Assertions.Expect(Reset(page)).ToHaveCountAsync(0);
  }

  [Fact]
  public async Task MoveACardWithAFingerAndStillPlayWithATap()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    foreach (var bid in new[] { "One", "Pass", "Pass", "Pass" })
      await PostAsync(api, $"/api/games/{code}/players/{ids[(await GameAsync(api, code)).CurrentSeat!.Value]}/bids", new { bid });
    var me = ids[(await GameAsync(api, code)).CurrentSeat!.Value];
    var path = $"/games/{code}/play?playerId={me}";
    var page = await OpenAsync(path, 390, 844, touch: true);

    // While naming trump: the order made now is still there once it is named.
    var before = await OrderAsync(page);
    await DragWithAFingerAsync(page, before[5], onto: before[1]);
    string[] mine = [before[0], before[5], before[1], before[2], before[3], before[4]];
    await ExpectOrderAsync(page, mine);
    await PostAsync(api, $"/api/games/{code}/players/{me}/trump", new { suit = nameof(Suit.Spades) });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
    await ExpectOrderAsync(page, mine);

    // Your turn: a drag up over the felt neither chooses nor plays the card; a tap chooses it, and a second plays it.
    await DragWithAFingerAsync(page, mine[2], onto: mine[4], up: 260);
    mine = [mine[0], mine[1], mine[3], mine[4], mine[2], mine[5]];
    await ExpectOrderAsync(page, mine);
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-state=selected]")).ToHaveCountAsync(0);
    (await GameAsync(api, code, me)).Hand.Should().HaveCount(6, "a drag never plays a card");
    await ShootAsync(page, "64-arranged-play-mobile", 390, 844);

    await Card(page, mine[1]).TapAsync();
    await Assertions.Expect(Card(page, mine[1])).ToHaveAttributeAsync("data-state", "selected");
    await page.Locator("[data-testid=play]").TapAsync();
    await Assertions.Expect(page.Locator($"[data-testid=trick-bottom] [data-testid={mine[1]}]")).ToBeVisibleAsync();
    await ExpectOrderAsync(page, [mine[0], .. mine[2..]]);

    // Only this page knew of it: a reload shows the automatic order.
    await page.ReloadAsync();
    await page.Locator("[data-testid=hand]").WaitForAsync();
    await Assertions.Expect(Reset(page)).ToHaveCountAsync(0);
  }

  [Fact]
  public async Task HoldACardStillInTheAirAsTheBiddingEnds()
  {
    using var api = app.Api();
    var (code, ids) = await SitDownAsync(api);
    var dealer = (await GameAsync(api, code)).Dealer!.Value;
    // Watching the deal: the cards still carry its motion through the bidding (#527).
    var page = await OpenAsync($"/games/{code}/play?playerId={ids[(dealer + 2) % 4]}", 390, 844, touch: true, meanwhile: () => DealAsync(api, code, ids));
    foreach (var bid in new[] { "One", "Pass", "Pass" })
      await PostAsync(api, $"/api/games/{code}/players/{ids[(await GameAsync(api, code)).CurrentSeat!.Value]}/bids", new { bid });
    var cards = await OrderAsync(page);
    await Assertions.Expect(Card(page, cards[0])).ToHaveAttributeAsync("data-motion", "dealt");

    var (from, to) = (await CentreAsync(page, cards[1]), await CentreAsync(page, cards[4]));
    var cdp = await page.Context.NewCDPSessionAsync(page);
    await TouchAsync(cdp, "touchStart", from);
    for (var i = 1; i <= 12; i++)
      await TouchAsync(cdp, "touchMove", (from.X + (to.X - from.X) * i / 12, from.Y - 60f * i / 12));
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-lifted]")).ToHaveAttributeAsync("data-testid", cards[1]);
    await AtRestAsync(page);
    await page.EvaluateAsync("""
      () => {
        window.places = new Set();
        const look = () => {
          places.add([...document.querySelectorAll('[data-testid=hand] > [data-testid^="card-"]')]
            .map(c => c.getBoundingClientRect()).map(r => `${Math.round(r.left)},${Math.round(r.top)}`).join(' '));
          requestAnimationFrame(look);
        };
        look();
      }
      """);

    await PostAsync(api, $"/api/games/{code}/players/{ids[dealer]}/bids", new { bid = "Pass" });
    await Assertions.Expect(Card(page, cards[0])).Not.ToHaveAttributeAsync("data-motion", "dealt");
    await page.WaitForTimeoutAsync(300);
    (await page.EvaluateAsync<string[]>("() => [...places]")).Should().ContainSingle("the finger hasn't moved, so no card does");

    await TouchAsync(cdp, "touchEnd");
    await ExpectOrderAsync(page, [cards[0], cards[2], cards[3], cards[4], cards[1], cards[5]]);
  }

  [Theory]
  [InlineData("en", "wood", 320, 568)]
  [InlineData("en", "neon", 375, 667)]
  [InlineData("es", "wood", 390, 844)]
  [InlineData("es", "neon", 320, 568)]
  public async Task FitResetOnANarrowPhone(string language, string theme, int width, int height)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    var current = (await GameAsync(api, code)).CurrentSeat!.Value;
    foreach (var (who, seat) in new[] { ("bidding", current), ("waiting", (current + 2) % 4) })
    {
      var page = await OpenAsync($"/games/{code}/play?playerId={ids[seat]}", width, height, touch: true, theme, language);
      var cards = await OrderAsync(page);
      await DragWithAFingerAsync(page, cards[0], onto: cards[5]);
      await ExpectOrderAsync(page, [.. cards[1..], cards[0]]);

      await ResetFitsAsync(page);
      await ShootAsync(page, $"64-reset-{who}-{language}-{theme}-{width}", width, height);
    }
  }

  [Fact]
  public async Task MoveACardWithTheKeyboard()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    var page = await OpenAsync($"/games/{code}/play?playerId={ids[0]}", 1280, 800, touch: false);
    var cards = await OrderAsync(page);

    await page.Locator("[data-testid=arrange-cards]").FocusAsync();
    await page.Keyboard.PressAsync("Enter");
    var slider = page.Locator($"[data-testid={cards[0].Replace("card-", "place-")}]");
    await slider.FocusAsync();
    await page.Keyboard.PressAsync("ArrowRight");

    await ExpectOrderAsync(page, [cards[1], cards[0], .. cards[2..]]);
    await Assertions.Expect(slider).ToBeFocusedAsync();
    await Assertions.Expect(slider).ToHaveAttributeAsync("aria-valuetext", "place 2 of 6");
    await NeverScrollsAsync(page, 1280, 800);
  }

  private static ILocator Reset(IPage page) => page.Locator("[data-testid=reset-order]");

  private static ILocator Card(IPage page, string card) => page.Locator($"[data-testid=hand] > [data-testid={card}]");

  /// <summary>The hand's cards as they lie, left to right: "card-KS", …</summary>
  private static Task<string[]> OrderAsync(IPage page) => page.EvaluateAsync<string[]>(
    "() => [...document.querySelectorAll('[data-testid=hand] > [data-testid^=\"card-\"]')].sort((a, b) => a.getBoundingClientRect().left - b.getBoundingClientRect().left).map(c => c.dataset.testid)");

  private static async Task ExpectOrderAsync(IPage page, string[] expected)
  {
    // In the page's order (a screen reader's) and, once at rest, on the screen.
    await page.WaitForFunctionAsync(
      "want => !document.querySelector('[data-testid=hand][data-dragging]') && [...document.querySelectorAll('[data-testid=hand] > [data-testid^=\"card-\"]')].map(c => c.dataset.testid).join() === want",
      string.Join(',', expected), new() { Timeout = 10_000 });
    await AtRestAsync(page);
    (await OrderAsync(page)).Should().Equal(expected);
  }

  private static Task AtRestAsync(IPage page) =>
    page.WaitForFunctionAsync("() => [...document.querySelectorAll('[data-testid=hand] > *')].every(c => c.getAnimations().every(a => a.playState !== 'running'))");

  private static async Task<(float X, float Y)> CentreAsync(IPage page, string card)
  {
    var box = (await Card(page, card).BoundingBoxAsync())!;
    return (box.X + box.Width / 2, box.Y + box.Height / 2);
  }

  /// <summary>One finger, as the browser gets it from a touch screen: down on a card, over to another, and up.</summary>
  private static async Task DragWithAFingerAsync(IPage page, string card, string onto, float up = 0)
  {
    var (from, to) = (await CentreAsync(page, card), await CentreAsync(page, onto));
    var cdp = await page.Context.NewCDPSessionAsync(page);
    await TouchAsync(cdp, "touchStart", from);
    for (var i = 1; i <= 12; i++)
      await TouchAsync(cdp, "touchMove", (from.X + (to.X - from.X) * i / 12, from.Y - up * i / 12));
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-lifted]")).ToHaveAttributeAsync("data-testid", card);
    await TouchAsync(cdp, "touchEnd");
    await cdp.DetachAsync();
  }

  private static Task TouchAsync(ICDPSession cdp, string type, params (float X, float Y)[] points) =>
    cdp.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object> { ["type"] = type, ["touchPoints"] = points.Select(p => new { x = p.X, y = p.Y }).ToArray() });

  /// <summary>RESET stands clear of the status line's words, your badge and the cards, and is a whole finger's target.</summary>
  private static async Task ResetFitsAsync(IPage page)
  {
    var problems = await page.EvaluateAsync<string[]>("""
      () => {
        const box = e => e.getBoundingClientRect();
        const reset = document.querySelector('[data-testid=reset-order]'), r = box(reset);
        const over = (name, b) => (b.left < r.right - .5 && b.right > r.left + .5 && b.top < r.bottom - .5 && b.bottom > r.top + .5 ? [`RESET over ${name}`] : []);
        const words = [...document.querySelectorAll('[data-testid=status], [data-testid=status-detail]')];
        const reach = getComputedStyle(reset, '::before');
        return [
          ...words.flatMap(w => over(w.dataset.testid, box(w))),
          ...over('your badge', box(document.querySelector('[data-testid=my-badge]'))),
          ...[...document.querySelectorAll('[data-testid=hand] > [data-testid^="card-"]')].flatMap(c => over(c.dataset.testid, box(c))),
          ...words.filter(w => w.scrollHeight > w.clientHeight + 4).map(w => `cut short: ${w.textContent}`),
          ...(r.left < 0 || r.right > innerWidth ? [`off the screen: ${r.left} to ${r.right}`] : []),
          ...(parseFloat(reach.height) < 43.5 || parseFloat(reach.width) < 43.5 ? [`tap area ${reach.width} by ${reach.height}`] : []),
        ];
      }
      """);
    problems.Should().BeEmpty();
  }

  private static async Task NeverScrollsAsync(IPage page, int width, int height) =>
    (await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, document.documentElement.scrollHeight]"))
      .Should().Equal([width, height], "the table never scrolls");

  private static async Task ShootAsync(IPage page, string file, int width, int height)
  {
    System.IO.Directory.CreateDirectory(Screens.Directory);
    await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"{file}.png"), Animations = ScreenshotAnimations.Disabled });
    await NeverScrollsAsync(page, width, height);
  }

  private async Task<IPage> OpenAsync(string path, int width, int height, bool touch, string theme = "wood", string language = "en", Func<Task>? meanwhile = null)
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = touch });
    await SeatBook.RememberIn(context, path);
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); localStorage.setItem('hoss-settings', '{JsonSerializer.Serialize(new { language })}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync(path);
    if (meanwhile is not null)
    {
      // Once the pairing reveal has played: a deal under it would fly in only after it. The table can be on screen a moment
      // before the reveal is, so its absence alone may only mean that it hasn't come up yet.
      var reveal = page.Locator("[data-testid=pairing-reveal]");
      await reveal.WaitForAsync(new() { State = WaitForSelectorState.Attached, Timeout = 15_000 });
      await Assertions.Expect(reveal).ToHaveCountAsync(0, new() { Timeout = 15_000 });
      await meanwhile();
    }
    // Every card, at rest: one still flying in from the dealer isn't taken.
    await Assertions.Expect(page.Locator("[data-testid=hand] > [data-testid^=card-]")).ToHaveCountAsync(6);
    await AtRestAsync(page);
    return page;
  }

  /// <summary>Four people sit down, ready up and are dealt; the player of each seat.</summary>
  private static async Task<(int Code, Dictionary<int, int> Ids)> DealAsync(HttpClient api)
  {
    var (code, ids) = await SitDownAsync(api);
    await DealAsync(api, code, ids);
    return (code, ids);
  }

  private static async Task DealAsync(HttpClient api, int code, Dictionary<int, int> ids) =>
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[(await GameAsync(api, code)).Dealer!.Value] });

  private static async Task<(int Code, Dictionary<int, int> Ids)> SitDownAsync(HttpClient api)
  {
    var code = await NewGame.CreateAsync(api);
    var ids = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Ana", Team.NorthSouth), ("Ben", Team.EastWest), ("Cy", Team.NorthSouth), ("Dee", Team.EastWest) })
    {
      var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team = team.ToString() });
      joined.EnsureSuccessStatusCode();
      var seat = (await joined.Content.ReadFromJsonAsync<Hoss.Features.JoinGame.JoinGameResponse>())!;
      ids[seat.Seat] = seat.PlayerId;
    }
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", new { });
    return (code, ids);
  }

  private static async Task PostAsync(HttpClient api, string path, object body) => (await api.PostAsJsonAsync(path, body)).EnsureSuccessStatusCode();

  private static async Task<GameResponse> GameAsync(HttpClient api, int code, int? player = null) =>
    (await api.GetFromJsonAsync<GameResponse>($"/api/games/{code}{(player is { } id ? $"?playerId={id}" : "")}"))!;
}
