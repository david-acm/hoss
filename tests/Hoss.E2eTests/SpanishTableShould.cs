using Hoss.Domain;
using Hoss.Features.GetFeatures;
using static Hoss.E2eTests.PhoneFitShould;

namespace Hoss.E2eTests;

/// <summary>
/// Hoss in Spanish, phase 2 (docs/spanish-glossary.md): every stage of the table speaks Spanish and still fits with no
/// scroll at the three supported sizes, the short phone and an upright tablet, in both themes, since Spanish runs longer
/// than English. On a phone the table is measured as <see cref="PhoneFitShould"/> does (nothing overlaps, nothing is
/// cut short). Each Spanish frame (es-table-*) has its English twin (en-table-*) from the same game, for the owner's
/// side-by-side review.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SpanishTableShould(HossAppFixture app)
{
  private const int MaxHands = 60;

  /// <summary>As the Settings row leaves it once Español is picked.</summary>
  private static readonly Dictionary<string, string> PickedSpanish = new() { ["hoss-settings"] = """{"language":"es"}""" };

  /// <summary>
  /// Every frame (the owner's side-by-side review) only off CI or with HOSS_E2E_ALL_FRAMES=1: on CI the Spanish frames at
  /// the phone, the short phone and the desktop, where Spanish is tightest, so the shard keeps inside its time limit.
  /// </summary>
  private static readonly bool AllFrames =
    Environment.GetEnvironmentVariable("CI") != "true" || Environment.GetEnvironmentVariable("HOSS_E2E_ALL_FRAMES") == "1";

  /// <summary>The three supported sizes, the short phone and the smallest tablet held upright (on CI: phone, short phone, desktop).</summary>
  private static readonly (string Name, int Width, int Height)[] Sizes = AllFrames
    ? [.. Screens.Viewports, ("se-safari", 375, 553), ("ipad-mini", 744, 1133)]
    : [Screens.Viewports[0], ("se-safari", 375, 553), Screens.Viewports[1]];

  /// <summary>Spanish, and its English twin for the review (Spanish only on CI).</summary>
  private static readonly bool[] Languages = AllFrames ? [true, false] : [true];

  private static readonly string[] Themes = ["wood", "neon"];

  [Fact]
  public async Task FitTheBiddingInSpanish()
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    foreach (var bid in new[] { "Pass", "Two" })
      await BidAsync(api, code, ids, bid);
    var game = await GameAsync(api, code);

    await CaptureAsync("bidding", Table(code, ids[game.CurrentSeat!.Value]), async (page, es) =>
    {
      await page.Locator("[data-testid=bid-pad]").WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(es ? "TU APUESTA" : "YOUR BID");
      await Assertions.Expect(page.Locator("[data-testid=bid-Pass]")).ToHaveTextAsync(es ? "PASO" : "PASS");
    });

    await CaptureAsync("bidding-waiting", Table(code, ids[(game.CurrentSeat!.Value + 1) % 4]), async (page, es) =>
      await Assertions.Expect(page.Locator("[data-testid=bid-next]")).ToContainTextAsync(es ? "SIGUE" : "BIDS NEXT"));
  }

  [Fact]
  public async Task FitNamingTrumpInSpanish()
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    foreach (var bid in new[] { "Four", "Pass", "Pass", "Pass" })
      await BidAsync(api, code, ids, bid);
    var picker = (await GameAsync(api, code)).CurrentSeat!.Value;

    await CaptureAsync("trump", Table(code, ids[picker]), async (page, es) =>
    {
      await page.ClickAsync("[data-testid=trump-suit-Diamonds]", new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=confirm-trump]")).ToHaveTextAsync(es ? "CONFIRMAR DIAMANTES" : "CONFIRM DIAMONDS");
      await Assertions.Expect(page.Locator("[data-testid=trump-title]")).ToHaveTextAsync(es ? "ELIGE EL TRUMP" : "NAME TRUMP");
    });
  }

  [Fact]
  public async Task FitTheHossSwapInSpanish()
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    foreach (var bid in new[] { "Pass", "Pass", "Hoss", "Pass", "Pass", "Pass" })
      await BidAsync(api, code, ids, bid);
    await PostAsync(api, $"/api/games/{code}/players/{ids[0]}/trump", new { suit = "Spades" });

    await CaptureAsync("swap-ask", Table(code, ids[0]), async (page, es) =>
    {
      await page.Locator("[data-testid=hand] button[data-testid^=card-]").Last.ClickAsync(new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=swap]")).ToBeEnabledAsync();
      await Assertions.Expect(page.Locator("[data-testid=swap-ask]")).ToContainTextAsync(es ? "PÍDELE A" : "ASK");
    });

    await CaptureAsync("swap-ask-other", Table(code, ids[0]), async (page, es) =>
    {
      await page.ClickAsync("[data-testid=ask-other]", new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=ask-skip]")).ToContainTextAsync(es ? "NO, GRACIAS" : "NO THANKS");
    });

    var hand = (await ReadAsync<Hoss.Features.GetGame.GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={ids[0]}"))).Hand;
    await PostAsync(api, $"/api/games/{code}/players/{ids[0]}/partner-card", new { request = "BestOf", suit = "Spades", discard = hand[^1] });

    await CaptureAsync("swap-give", Table(code, ids[2]), async (page, es) =>
    {
      await Assertions.Expect(page.Locator("[data-testid=give]")).ToBeEnabledAsync();
      await Assertions.Expect(page.Locator("[data-testid=give]")).ToContainTextAsync(es ? "DALE" : "GIVE");
    });
  }

  [Fact]
  public async Task FitTrickPlayAndTheGameInfoInSpanish()
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    foreach (var bid in new[] { "Two", "Pass", "Pass", "Pass" })
      await BidAsync(api, code, ids, bid);
    var bidder = (await GameAsync(api, code)).CurrentSeat!.Value;
    await PostAsync(api, $"/api/games/{code}/players/{ids[bidder]}/trump", new { suit = "Spades" });
    for (var i = 0; i < 2; i++)
      await PlayAnyCardAsync(api, code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]);
    var next = ids[(await GameAsync(api, code)).CurrentSeat!.Value];

    await CaptureAsync("trick", Table(code, next), async (page, es) =>
    {
      await page.Locator("[data-testid=hand] button[data-state=normal]").First.ClickAsync(new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=play]")).ToContainTextAsync(es ? "JUGAR" : "PLAY");
      await Assertions.Expect(page.Locator("[data-testid=trick-area] [data-testid=card-tag]").First).ToContainTextAsync(es ? "GANA" : "WINNING");
    });

    await CaptureAsync("info-sheet", Table(code, next), async (page, es) =>
    {
      await page.ClickAsync("[data-testid=game-info]", new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=game-info-sheet] .head h2")).ToHaveTextAsync(es ? "LA PARTIDA" : "GAME INFO");
    });
  }

  [Fact]
  public async Task FitTheHandSummaryAndTheWonScreenInSpanish()
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, ids) = await SeatAsync(api);

    await PlayHandAsync(api, code, ids);
    await CaptureAsync("summary", Table(code, ids[0]), async (page, es) =>
    {
      await page.Locator("[data-testid=hand-summary]").WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid=summary-hand]")).ToHaveTextAsync(es ? "RONDA 1" : "HAND 1");
    });

    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(MaxHands, "North-South bids one every hand, so they reach 31 long before this");
      await PlayHandAsync(api, code, ids);
    }

    await CaptureAsync("won", Table(code, ids[0]), async (page, es) =>
    {
      await page.Locator("[data-testid=history-row]").Last.WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToContainTextAsync(es ? "¡GANAMOS!" : "WE WIN!");
      await Assertions.Expect(page.Locator("#history-title")).ToHaveTextAsync(es ? "RONDA A RONDA" : "HAND BY HAND");
      var spill = await page.EvaluateAsync<string[]>("""
        () => [...document.querySelectorAll('[data-testid=hand-history] th, [data-testid=hand-history] td')].filter(c => {
          const r = c.getBoundingClientRect(), box = document.querySelector('[data-testid=hand-history]').getBoundingClientRect();
          return r.right > box.right + 1 || r.right > innerWidth;
        }).map(c => c.textContent.trim())
        """);
      spill.Should().BeEmpty($"the hand-by-hand table fits its box at {page.ViewportSize!.Width}px ({(es ? "Spanish" : "English")})");
    });
  }

  /// <summary>
  /// Captures the screen in Spanish (es-table-*) and in English (en-table-*) at <see cref="Sizes"/> in both themes:
  /// no scroll, and on a phone nothing overlaps or is cut short (<see cref="PhoneFitShould.Problems"/>).
  /// </summary>
  private async Task CaptureAsync(string step, string path, Func<IPage, bool, Task> ready)
  {
    foreach (var theme in Themes)
      foreach (var es in Languages)
        await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"{(es ? "es" : "en")}-table-{step}-{theme}", path, async page =>
        {
          await ready(page, es);
          (await page.EvaluateAsync<string>("document.documentElement.lang")).Should().Be(es ? "es" : "en");
          await page.EvaluateAsync("document.fonts.ready");
          await page.WaitForFunctionAsync(Settled);
          if (page.ViewportSize!.Width < 400)
          {
            var problems = await page.EvaluateAsync<string[]>(Problems);
            string.Join(Environment.NewLine, problems).Should()
              .BeEmpty($"{step} fits a {page.ViewportSize.Width}x{page.ViewportSize.Height} phone ({theme}, {(es ? "Spanish" : "English")})");
          }
        }, Sizes, theme, es ? PickedSpanish : null);
  }

  private static string Table(int code, int playerId) => $"/games/{code}/play?playerId={playerId}";
}
