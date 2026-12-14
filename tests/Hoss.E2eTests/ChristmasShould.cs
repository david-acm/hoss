using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.JoinGame;
using Hoss.Ui.Theme;
using static Hoss.E2eTests.SummaryShould;

namespace Hoss.E2eTests;

/// <summary>
/// The Christmas layer in a real browser, forced on through the host's season calendar: the dressed-up logo and the
/// snowfall on the landing page and in the lobby, the snowy card backs and the felt's corner ornament at the table
/// (bidding and trick play), the holly
/// or star on the hand summary and the snowflakes by the winner's crown, in both themes, at the three supported sizes and
/// an iPhone's visible area. Every frame fits without scrolling, and the logo keeps clear of the feedback button.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ChristmasShould(HossAppFixture app)
{
  /// <summary>The three supported sizes and an iPhone 15 in Safari (its visible area).</summary>
  private static readonly (string Name, int Width, int Height)[] Sizes = [.. Screens.Viewports, ("iphone", 393, 659)];

  /// <summary>An iPhone 15/16 Pro drawn edge to edge, the Dynamic Island band on top and the home indicator below.</summary>
  private static readonly (string Name, int Width, int Height)[] Island = [("iphone-island", 393, 852)];

  /// <summary>
  /// A frame at each of <see cref="Sizes"/>, then one on the edge-to-edge iPhone, where nothing a player taps or reads
  /// may sit in the island's or the home indicator's band (the snow, being decoration, may).
  /// </summary>
  private async Task CaptureAsync(string step, string path, Func<IPage, Task> prepare, string theme, string? seatOf = null, bool touch = true)
  {
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, path, prepare, Sizes, theme, seatOf: seatOf, touch: touch);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, path, async page =>
    {
      await prepare(page);
      await Screens.AssertClearOfSafeAreaAsync(page, Screens.SafeArea.DynamicIsland, step);
    }, Island, theme, seatOf: seatOf, touch: touch, safeArea: Screens.SafeArea.DynamicIsland);
  }

  [Theory]
  [InlineData("wood", "folk")]
  [InlineData("neon", "arcade")]
  public async Task DressTheLandingPageWithoutScrolling(string theme, string style)
  {
    using var season = app.InSeason(Season.Christmas);

    await CaptureAsync($"40-christmas-landing-{theme}", "/", async page =>
    {
      var logo = page.Locator("h1 [data-testid=logo]");
      await Assertions.Expect(logo.Locator("[data-testid=logo-season]")).ToHaveAttributeAsync("data-style", style);
      await Assertions.Expect(logo).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await AssertSnowStaysBehindAsync(page);

      var plaque = (await logo.BoundingBoxAsync())!;
      var button = (await page.Locator("[data-testid=feedback-button]").BoundingBoxAsync())!;
      var overlaps = plaque.X < button.X + button.Width && button.X < plaque.X + plaque.Width
                  && plaque.Y < button.Y + button.Height && button.Y < plaque.Y + plaque.Height;
      overlaps.Should().BeFalse("the feedback button keeps the top-right corner to itself");
    }, theme, touch: false);
  }

  [Fact]
  public async Task LeaveTheLandingPagePlainOutOfSeason()
  {
    using var season = app.InSeason(Season.None);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");

    await Assertions.Expect(page.Locator("h1 [data-testid=logo]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=logo-season]")).ToHaveCountAsync(0);
    await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveCountAsync(0);
  }

  [Theory]
  [InlineData("wood", "folk")]
  [InlineData("neon", "arcade")]
  public async Task DressTheTableFromTheLobbyToTheWin(string theme, string style)
  {
    using var season = app.InSeason(Season.Christmas);
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();   // seat → player id
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    var alice = ids[0];
    await CaptureAsync($"41-christmas-lobby-{theme}", $"/games/{code}?playerId={alice}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=lobby]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=snowfall]")).ToHaveAttributeAsync("data-style", style);
      await AssertSnowStaysBehindAsync(page);
    }, theme, seatOf: $"/games/{code}/play?playerId={alice}");

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();
    var game = await GameAsync(api, code);
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });

    // Bidding: the face-down cards around the felt are flecked with snow.
    var bidder = ids[(await GameAsync(api, code)).CurrentSeat!.Value];
    await CaptureAsync($"42-christmas-bidding-{theme}", $"/games/{code}/play?playerId={bidder}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Bidding");
      await AssertSnowyCardBacksAsync(page);
      await Assertions.Expect(page.Locator("[data-testid=table] [data-testid=felt-season]")).ToHaveAttributeAsync("data-style", style);
    }, theme);

    // Trick play: one bid of one, spades trump, the leader's card on the felt.
    await PlayUntilACardIsOnTheFeltAsync(api, code, ids);
    var next = ids[(await GameAsync(api, code)).CurrentSeat!.Value];
    await CaptureAsync($"43-christmas-trick-{theme}", $"/games/{code}/play?playerId={next}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Playing");
      await AssertSnowyCardBacksAsync(page);
      await Screens.AssertTrumpMarkClearAsync(page, "a card led in season");
    }, theme);

    // The hand summary: holly (wood) or a star (neon) in the banner's corner.
    await PlayHandAsync(api, code, ids);
    (await GameAsync(api, code)).Stage.Should().Be(GameStage.ReadyToDeal);
    await CaptureAsync($"44-christmas-summary-{theme}", $"/games/{code}/play?playerId={alice}", async page =>
    {
      var sprig = page.Locator("[data-testid=hand-summary] [data-testid=summary-season]");
      await Assertions.Expect(sprig).ToHaveAttributeAsync("data-style", style);
      await Assertions.Expect(sprig).ToBeInViewportAsync(new() { Ratio = 1 });
    }, theme);

    // The win: a snowflake on each side of the crown.
    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(60, "North-South bids one every hand, so they reach 31 long before this");
      await PlayHandAsync(api, code, ids);
    }

    await CaptureAsync($"45-christmas-won-{theme}", $"/games/{code}/play?playerId={alice}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToHaveTextAsync("WE WIN!");
      await Assertions.Expect(page.Locator("[data-testid=won-season]")).ToHaveAttributeAsync("data-style", style);
    }, theme);
  }

  /// <summary>Deals are done; bids until trump is named, then plays the leader's first legal card.</summary>
  private static async Task PlayUntilACardIsOnTheFeltAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids)
  {
    for (var step = 0; step < 20; step++)
    {
      var game = await GameAsync(api, code);
      var seat = game.CurrentSeat!.Value;
      switch (game.Stage)
      {
        case GameStage.Bidding:
          var ours = new Seat(seat).Team == Team.NorthSouth && game.Bids.All(b => new Seat(b.Seat).Team != Team.NorthSouth || b.Bid == Bid.Pass);
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = ours ? "One" : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = "Spades" });
          break;
        case GameStage.Playing:
          await PlayAnyCardAsync(api, code, ids[seat]);
          return;
        default:
          throw new InvalidOperationException($"Unexpected stage {game.Stage} before the first card.");
      }
    }

    throw new InvalidOperationException("No card reached the felt.");
  }

  /// <summary>The snow is behind the page (z-index -1) and never takes a tap.</summary>
  private static async Task AssertSnowStaysBehindAsync(IPage page)
  {
    var snow = page.Locator("[data-testid=snowfall]");
    (await snow.Locator("svg.flake").CountAsync()).Should().BeInRange(8, 16, "a light snowfall");
    (await snow.EvaluateAsync<string>("e => getComputedStyle(e).pointerEvents")).Should().Be("none");
    (await snow.EvaluateAsync<string>("e => getComputedStyle(e).zIndex")).Should().Be("-1");
  }

  /// <summary>
  /// The face-down cards paint the season's back: the theme's stripes under a tiled snowflake. The desktop table shows
  /// the other seats' backs around the felt; a phone's table has none, but the token is laid over the theme there too.
  /// </summary>
  private static async Task AssertSnowyCardBacksAsync(IPage page)
  {
    (await page.EvaluateAsync<string>("getComputedStyle(document.documentElement).getPropertyValue('--hoss-card-back')"))
      .Should().Contain("data:image/svg+xml");
    if (page.ViewportSize!.Width < 1024)
      return;
    var back = page.Locator("[data-testid^=card-backs-] .back").First;
    await Assertions.Expect(back).ToBeVisibleAsync();
    (await back.EvaluateAsync<string>("e => getComputedStyle(e).backgroundImage")).Should().Contain("data:image/svg+xml");
  }
}
