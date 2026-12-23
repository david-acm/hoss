using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;

namespace Hoss.E2eTests;

/// <summary>
/// "Play with your family" (flag <c>FamilyInvite</c>, issue 304) in a real browser: after a game Alice played with three
/// bots, the game-won screen shows the quiet line under PLAY AGAIN and HOME at every supported size and on a short phone,
/// in both themes and in Spanish, without scrolling; a tap opens a new friends table's lobby with Alice seated, the
/// six-digit code and INVITE / COPY LINK.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed partial class FamilyInviteShould(HossAppFixture app)
{
  private const string IphoneUa =
    "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1";

  [Fact]
  public async Task OfferTheFamilyLineAfterABotsGameAndOpenANewLobbyFromIt()
  {
    using var flags = app.WithFlags(HossFeatures.FamilyInvite, HossFeatures.Spanish);
    var (code, alice) = await FinishedBotsGameAsync();
    var path = $"/games/{code}/play?playerId={alice}";
    var problems = new List<string>();

    var sizes = Screens.Viewports.Append(("short", 375, 553));
    foreach (var (theme, locale) in new[] { ("wood", "en-US"), ("neon", "en-US"), ("wood", "es-MX") })
    {
      foreach (var (name, width, height) in sizes)
      {
        var page = await PageAsync(width, height, theme, locale, path);
        await page.GotoAsync(path);
        var line = page.Locator("[data-testid=family-invite]");
        await Assertions.Expect(line).ToHaveTextAsync(locale == "en-US" ? "Play with your family" : "Juega con tu familia", new() { Timeout = 10_000 });
        await page.WaitForTimeoutAsync(2500);   // the screen's entrance settles
        await Assertions.Expect(line).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=play-again]")).ToBeInViewportAsync(new() { Ratio = 1 });

        var found = await page.EvaluateAsync<string[]>("""
          () => {
            const out = [], R = e => e.getBoundingClientRect();
            const line = R(document.querySelector('[data-testid=family-invite]'));
            for (const b of document.querySelectorAll('.actions button')) {
              const r = R(b);
              if (line.top < r.bottom - 1) out.push(`the line is not under ${b.dataset.testid}`);
            }
            if (line.height < 44) out.push(`the line is ${line.height}px tall`);
            if (document.querySelector('[data-testid=family-invite-error]')) out.push('an error line shows');
            if (document.documentElement.scrollHeight > innerHeight) out.push(`scrolls ${document.documentElement.scrollHeight} of ${innerHeight}`);
            if (document.documentElement.scrollWidth > innerWidth) out.push('scrolls sideways');
            return out;
          }
          """);
        problems.AddRange(found.Select(p => $"{theme} {locale} {name} {width}x{height}: {p}"));
        Directory.CreateDirectory(Path.Join("test-results", "screenshots"));
        await page.ScreenshotAsync(new() { Path = Path.Join("test-results", "screenshots", $"family-invite-{theme}-{locale}-{name}.png") });
        await page.Context.CloseAsync();
      }
    }

    problems.Should().BeEmpty(string.Join("; ", problems));

    // The tap: a new friends table, Alice seated as its host, its lobby with the code and the invite.
    var phone = await PageAsync(390, 844, "wood", "en-US", path);
    await phone.GotoAsync(path);
    await phone.ClickAsync("[data-testid=family-invite]");
    await phone.WaitForURLAsync(LobbyPage(), new() { Timeout = 10_000 });
    var lobby = LobbyPage().Match(phone.Url);
    lobby.Groups["game"].Value.Should().NotBe(code);
    await Assertions.Expect(phone.Locator("[data-testid=game-code]")).ToHaveTextAsync(lobby.Groups["game"].Value);
    // COPY LINK always; INVITE only where the browser has navigator.share (the test browser has not) or in the app.
    await Assertions.Expect(phone.Locator("[data-testid=copy-link]")).ToBeVisibleAsync();
    await Assertions.Expect(phone.Locator("[data-testid=lobby]")).ToContainTextAsync("Alice");
    await phone.ScreenshotAsync(new() { Path = Path.Join("test-results", "screenshots", "family-invite-lobby.png") });
    await phone.Context.CloseAsync();
  }

  [GeneratedRegex(@"/games/(?<game>\d+)\?playerId=\d+$")]
  private static partial Regex LobbyPage();

  private async Task<IPage> PageAsync(int width, int height, string theme, string locale, string seatPath)
  {
    var phone = width < 500;
    var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = phone,
      IsMobile = phone,
      UserAgent = phone ? IphoneUa : null,
      Locale = locale,
    });
    var lang = locale.StartsWith("es", StringComparison.Ordinal)
      ? "localStorage.setItem('hoss-settings', JSON.stringify({ language: 'es' }));"
      : "";
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); {lang}");
    await SeatBook.RememberIn(context, seatPath);
    return await context.NewPageAsync();
  }

  /// <summary>
  /// Alice and three Medium bots (they finish a game sooner than Easy ones) in a lobby filled with + ADD BOT, which the
  /// screen treats as PLAY WITH BOTS does, played to the end: the bots move by themselves, Alice through the API (passing
  /// when she may, any legal card, a card when her partner goes Hoss, the deal when it is hers).
  /// </summary>
  private async Task<(string Code, int Alice)> FinishedBotsGameAsync()
  {
    using var api = app.Api();
    var code = await SummaryShould.CreateGameAsync(api);
    var alice = (await SummaryShould.ReadAsync<JoinGameResponse>(
      await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alice", team = "NorthSouth" }))).PlayerId;
    foreach (var team in new[] { "NorthSouth", "EastWest", "EastWest" })
      (await api.PostAsJsonAsync($"/api/games/{code}/players/{alice}/bots", new { team, level = "Medium" })).EnsureSuccessStatusCode();
    (await api.PostAsync($"/api/games/{code}/players/{alice}/ready", null)).EnsureSuccessStatusCode();

    var until = DateTime.UtcNow.AddMinutes(6);
    while (true)
    {
      var game = await SummaryShould.ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={alice}"));
      DateTime.UtcNow.Should().BeBefore(until, "the bots game should finish (hand {0}, {1}, {2})", game.HandNumber, game.Stage, game.Scores);
      if (game.Stage == GameStage.Finished)
        return (code, alice);
      var mine = game.Players.Single(p => p.PlayerId == alice).Seat;
      using var move = game.Stage switch
      {
        GameStage.ReadyToDeal when game.Dealer == mine => await api.PostAsJsonAsync($"/api/games/{code}/hands", new { playerId = alice }),
        GameStage.Bidding when game.CurrentSeat == mine && game.LegalBids.Count > 0 =>
          await api.PostAsJsonAsync($"/api/games/{code}/players/{alice}/bids",
            new { bid = (game.LegalBids.Contains(Bid.Pass) ? Bid.Pass : game.LegalBids[0]).ToString() }),
        GameStage.SelectingTrump when game.CurrentSeat == mine =>
          await api.PostAsJsonAsync($"/api/games/{code}/players/{alice}/trump", new { suit = nameof(Suit.Spades) }),
        GameStage.Exchanging when game.CurrentSeat == mine && game.SittingOut == mine && game.Hand.Count > 0 =>
          await api.PostAsJsonAsync($"/api/games/{code}/players/{alice}/given-card", new { card = game.Hand[0] }),
        GameStage.Playing when game.CurrentSeat == mine && game.LegalPlays.Count > 0 =>
          await api.PostAsJsonAsync($"/api/games/{code}/players/{alice}/cards", new { card = game.LegalPlays[0] }),
        _ => null,
      };
      if (move is null)
        await Task.Delay(100);
    }
  }
}
