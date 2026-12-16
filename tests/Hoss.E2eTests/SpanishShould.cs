using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>
/// Hoss in Spanish (phase 1, behind the Spanish flag; docs/spanish-glossary.md): the landing page, the lobby and the
/// settings sheet speak Spanish and still fit with no scroll at the three supported sizes and the short phone, in both
/// themes, since Spanish runs longer than English. The language is the player's pick, as stored by the Settings row.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SpanishShould(HossAppFixture app)
{
  /// <summary>As the Settings row leaves it once Español is picked.</summary>
  private static readonly Dictionary<string, string> PickedSpanish = new() { ["hoss-settings"] = """{"language":"es"}""" };

  /// <summary>The three supported sizes and the short phone the landing page and the lobby have height steps for.</summary>
  private static readonly (string Name, int Width, int Height)[] Sizes = [.. Screens.Viewports, ("se-safari", 375, 553)];

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task FitTheLobbyInSpanish(string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (lobby, seated) = await LobbyWithOnePlayerAsync(api);

    // A newcomer: the name field and both teams' UNIRME buttons.
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"es-lobby-joining-{theme}", $"/games/{lobby}", async page =>
    {
      await Assertions.Expect(page.Locator(".lobby-header h1")).ToHaveTextAsync("SALA");
      await page.Locator("input[placeholder='Tu nombre']").FillAsync("Maximiliana");
      await Assertions.Expect(page.Locator("[data-testid=join-EastWest]")).ToBeEnabledAsync();
      await Assertions.Expect(page.Locator("[data-testid=team-EastWest] [data-testid=team-name]")).ToHaveTextAsync("EQUIPO LIBRE");
      (await page.EvaluateAsync<string>("document.documentElement.lang")).Should().Be("es");
    }, Sizes, theme, PickedSpanish);

    // A seated player: COPIAR ENLACE, + BOT (the pixel face has no room for AGREGAR BOT) and ¡A JUGAR!
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"es-lobby-seated-{theme}", $"/games/{lobby}?playerId={seated}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=ready]")).ToBeEnabledAsync();
      await Assertions.Expect(page.Locator("[data-testid=ready]")).ToHaveTextAsync("¡A jugar!");
      await Assertions.Expect(page.Locator("[data-testid=copy-link]")).ToHaveTextAsync("COPIAR ENLACE");
      await Assertions.Expect(page.Locator("[data-testid=add-bot-EastWest]")).ToContainTextAsync("BOT");
    }, Sizes, theme, PickedSpanish);
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task FitTheLandingPageInSpanish(string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var learn = app.WithFeature(HossFeatures.LearnMode);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"es-landing-{theme}", "/", async page =>
    {
      await Assertions.Expect(page.Locator(".tagline")).ToHaveTextAsync("4 JUGADORES · 2 EQUIPOS · A 31");
      await Assertions.Expect(page.Locator("[data-testid=play-friends] .tile-title")).ToHaveTextAsync("JUGAR CON AMIGOS");
      await Assertions.Expect(page.Locator("[data-testid=learn-to-play]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await AssertOneLineAsync(page, "[data-testid=show-join]");
      await AssertOneLineAsync(page, ".tagline");
    }, Sizes, theme, PickedSpanish);
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task FitTheWayBackToAGameAndItsQuestionInSpanish(string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    var seat = $"/games/{code}/play?playerId={viewer}";

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"es-landing-resume-{theme}", "/", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=resume-code]")).ToHaveTextAsync($"PARTIDA {code}");
      await Assertions.Expect(page.Locator("[data-testid=resume-score]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=resume-game]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
      // The owner's review: NOSOTROS 0 · ELLOS 0 stays on one line (ELLOS once dropped to a second at 390).
      await AssertOneLineAsync(page, "[data-testid=resume-score]");
      // The owner's pick: CONTINUAR, not SEGUIR, on one line beside the code.
      await Assertions.Expect(page.Locator("[data-testid=resume-game]")).ToHaveTextAsync("Continuar");
      await AssertOneLineAsync(page, "[data-testid=resume-game]");
      await AssertLeftOfAsync(page, "[data-testid=resume-code]", "[data-testid=resume-game]");
      await AssertLeftOfAsync(page, "[data-testid=resume-stage]", "[data-testid=resume-game]");
      (await page.Locator("[data-testid=resume-strip]").BoundingBoxAsync())!.Height.Should().BeLessThanOrEqualTo(80, "the way back stays a slim strip");
    }, Sizes, theme, PickedSpanish, seatOf: seat);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"es-landing-ask-{theme}", "/", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=resume-strip]")).ToBeVisibleAsync();
      await page.Locator("[data-testid=play-friends]").ClickAsync();
      await Assertions.Expect(page.Locator("[data-testid=resume-ask-title]")).ToHaveTextAsync($"Sigues en la partida {code}");
      await Assertions.Expect(page.Locator("[data-testid=resume-ask-new]")).ToBeInViewportAsync(new() { Ratio = 1 });
      // The owner's review: EMPEZAR OTRA (now NUEVA) once touched its button's edges on a phone; CONTINUAR is the owner's pick.
      await Assertions.Expect(page.Locator("[data-testid=resume-ask-resume]")).ToHaveTextAsync("CONTINUAR");
      await AssertRoomyAsync(page, "[data-testid=resume-ask-resume]");
      await AssertRoomyAsync(page, "[data-testid=resume-ask-new]");
    }, Sizes, theme, PickedSpanish, seatOf: seat);
  }

  /// <summary>A button's label sits on one line with comfortable room on each side, inside the button's border.</summary>
  private static async Task AssertRoomyAsync(IPage page, string selector)
  {
    const double Room = 10;
    var fit = await page.Locator(selector).EvaluateAsync<double[]>(
      """
      e => {
        const r = document.createRange(); r.selectNodeContents(e);
        const text = [...r.getClientRects()].filter(x => x.width > 0);
        const box = e.getBoundingClientRect(), s = getComputedStyle(e);
        const inner = box.width - parseFloat(s.borderLeftWidth) - parseFloat(s.borderRightWidth);
        const tops = text.map(x => x.top);
        return [Math.max(...text.map(x => x.right)) - Math.min(...text.map(x => x.left)), inner, Math.max(...tops) - Math.min(...tops)];
      }
      """);
    fit[2].Should().BeLessThan(1, $"{selector}'s label is on one line");
    fit[0].Should().BeLessThanOrEqualTo(fit[1] - 2 * Room, $"{selector}'s label ({fit[0]:0}px) keeps {Room}px each side in its {fit[1]:0}px button");
  }

  /// <summary>A text ends a few pixels before a button starts, so the button covers none of it.</summary>
  private static async Task AssertLeftOfAsync(IPage page, string selector, string button)
  {
    var right = await page.Locator(selector).EvaluateAsync<double>(
      """
      e => {
        const r = document.createRange(); r.selectNodeContents(e);
        return Math.max(...[...r.getClientRects()].filter(x => x.width > 0).map(x => x.right));
      }
      """);
    const double Air = 4;
    var left = (await page.Locator(button).BoundingBoxAsync())!.X;
    right.Should().BeLessThanOrEqualTo(left - Air, $"{selector} ends ({right:0}px) {Air}px before {button} starts ({left:0}px)");
  }

  /// <summary>Spanish runs longer: a line written to fit one line must not wrap onto a second.</summary>
  internal static async Task AssertOneLineAsync(IPage page, string selector)
  {
    var lines = await page.Locator(selector).EvaluateAsync<double>(
      """
      e => {
        const r = document.createRange(); r.selectNodeContents(e);
        const rects = [...r.getClientRects()].filter(x => x.width > 0);
        const tops = rects.map(x => x.top), h = Math.min(...rects.map(x => x.height));
        return Math.max(...tops) - Math.min(...tops) < h * 0.8 ? 1 : 2;
      }
      """);
    lines.Should().BeLessThanOrEqualTo(1, $"{selector} fits on one line");
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task FitTheSettingsSheetInSpanish(string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"es-settings-{theme}", "/", async page =>
    {
      await page.Locator("[data-testid=settings-button]").ClickAsync();
      await Assertions.Expect(page.Locator("#settings-title")).ToHaveTextAsync("AJUSTES");
      await Assertions.Expect(page.Locator("[data-testid=language-es]")).ToHaveAttributeAsync("aria-checked", "true");
      await Assertions.Expect(page.Locator("[data-testid=switch-language]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, Sizes, theme, PickedSpanish);
  }

  [Fact]
  public async Task SwitchToSpanishFromSettingsAtOnceAndRememberIt()
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, Locale = "en-US" });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=settings-button]").ClickAsync();
    await Assertions.Expect(page.Locator("#settings-title")).ToHaveTextAsync("SETTINGS");

    await page.Locator("[data-testid=language-es]").ClickAsync();

    await Assertions.Expect(page.Locator("#settings-title")).ToHaveTextAsync("AJUSTES");
    (await page.EvaluateAsync<string>("document.documentElement.lang")).Should().Be("es");
    await page.Locator("[data-testid=close-settings]").ClickAsync();
    await page.ReloadAsync();
    await Assertions.Expect(page.Locator("[data-testid=settings-button]")).ToHaveAttributeAsync("aria-label", "Ajustes");
  }

  [Fact]
  public async Task SpeakTheBrowsersLanguageWhenNothingWasPicked()
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, Locale = "es-MX" });
    var page = await context.NewPageAsync();

    await page.GotoAsync("/");

    await Assertions.Expect(page.Locator("[data-testid=settings-button]")).ToHaveAttributeAsync("aria-label", "Ajustes");
    (await page.EvaluateAsync<string?>("localStorage.getItem('hoss-settings')")).Should().BeNull("a detected language is not stored");
  }

  [Fact]
  public async Task StayEnglishWithTheFlagOffOnASpanishBrowser()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, Locale = "es-MX" });
    var page = await context.NewPageAsync();

    await page.GotoAsync("/");
    await page.Locator("[data-testid=settings-button]").ClickAsync();

    await Assertions.Expect(page.Locator("#settings-title")).ToHaveTextAsync("SETTINGS");
    await Assertions.Expect(page.Locator("[data-testid=switch-language]")).ToHaveCountAsync(0);
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepEnglishAsItWasWithTheFlagOn(string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"en-settings-flag-on-{theme}", "/", async page =>
    {
      await page.Locator("[data-testid=settings-button]").ClickAsync();
      await Assertions.Expect(page.Locator("#settings-title")).ToHaveTextAsync("SETTINGS");
      await Assertions.Expect(page.Locator("[data-testid=language-en]")).ToHaveAttributeAsync("aria-checked", "true");
    }, Sizes, theme, new Dictionary<string, string> { ["hoss-settings"] = """{"language":"en"}""" });
  }

  /// <summary>A lobby with one player seated (and the token learnt): the code and that player.</summary>
  private static async Task<(int Code, int PlayerId)> LobbyWithOnePlayerAsync(HttpClient api)
  {
    var created = await api.PostAsync("/api/games", content: null);
    created.EnsureSuccessStatusCode();
    var code = (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gameId").GetInt32();
    var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alexandra", team = "NorthSouth" });
    joined.EnsureSuccessStatusCode();
    return (code, (await joined.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("playerId").GetInt32());
  }
}
