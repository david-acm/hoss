using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// The way back to a game left by accident, in a real browser: a person at a table of bots goes to the landing
/// page, finds their game offered there, and lands back at the table with their hand.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ResumeGameShould(HossAppFixture app)
{
  // Bot tables get random deals in E2E, so the first move can also be the card a bot partner who went Hoss asked for.
  private static readonly Regex MyTurn = new("^(YOUR BID|PICK A CARD TO PLAY|GIVE A CARD TO .+)$");

  [Fact]
  public async Task TakeThePlayerBackToTheirTableFromTheLandingPage()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();   // the browser's own "leave site?" prompt
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"), new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn, new() { Timeout = 30_000 });
    var table = new Uri(page.Url).PathAndQuery;
    var code = Regex.Match(table, @"/games/(\d+)/").Groups[1].Value;

    await page.GotoAsync("/");

    var card = page.Locator("[data-testid=resume-strip]");
    await Assertions.Expect(card).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=resume-code]")).ToContainTextAsync(code);
    await page.ClickAsync("[data-testid=resume-game]");

    await Assertions.Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(table) + "$"));
    // The cards themselves: GIVE A CARD TO … tags the suggested gift, and that tag's test id starts with card- too.
    await Assertions.Expect(page.Locator("[data-testid=hand] .playing-card[data-testid^=card-]")).ToHaveCountAsync(6);

    var seat = new Dictionary<string, string> { ["hoss-seat"] = await page.EvaluateAsync<string>("localStorage.getItem('hoss-seat')") };
    foreach (var theme in new[] { "wood", "neon" })
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"01d-landing-resume-{theme}", "/", p =>
        Assertions.Expect(p.Locator("[data-testid=resume-strip]")).ToBeVisibleAsync(), theme, seat);
    await context.DisposeAsync();
  }

  /// <summary>
  /// RESUME on BACK TO YOUR GAME is a filled MudButton, which MudBlazor paints flat in Primary unless the page reaches
  /// it: on wood it wears the polished brass face of the other main buttons (#148), on neon it stays the flat yellow.
  /// The lobby's I'M READY, the button that follows it, is the same kind of button.
  /// </summary>
  [Fact]
  public async Task FaceTheResumeAndReadyButtonsInBrassOnWoodOnly()
  {
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    using var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = "Alice", team = "NorthSouth" });
    joined.EnsureSuccessStatusCode();
    var playerId = (await joined.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("playerId").GetInt32();
    var seat = SeatBook.Stored(code, playerId);

    foreach (var (theme, brass) in new[] { ("wood", true), ("neon", false) })
    {
      await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); localStorage.setItem('hoss-seat', {JsonSerializer.Serialize(seat)});");
      var page = await context.NewPageAsync();

      await page.GotoAsync("/");
      var resume = page.Locator("[data-testid=resume-game]");
      await resume.WaitForAsync();
      (await FaceOf(resume)).Should().Be(brass ? "brass" : "flat", $"RESUME on {theme}");

      await page.GotoAsync($"/games/{code}?playerId={playerId}");
      var ready = page.Locator("[data-testid=ready]");
      await Assertions.Expect(ready).ToBeEnabledAsync();
      (await FaceOf(ready)).Should().Be(brass ? "brass" : "flat", $"I'M READY on {theme}");
    }
  }

  /// <summary>
  /// The owner's slim strip: with a game going the landing page keeps its full-size logo at the top, the way back is a
  /// band about 70px tall right under the sign's tagline, and the fan and the tiles keep their places below it, at
  /// every supported size and with nothing scrolling.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepTheLogoFullSizeAndTheWayBackSlimUnderIt(string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);

    foreach (var (name, width, height) in Screens.Viewports)
    {
      var plain = await LogoHeightAsync(width, height, theme, seatOf: null);

      await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"01e-landing-strip-{theme}", "/", async page =>
      {
        var strip = page.Locator("[data-testid=resume-strip]");
        await Assertions.Expect(strip).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-testid=resume-code]")).ToContainTextAsync(code.ToString());
        var logo = (await page.Locator("h1.logo").BoundingBoxAsync())!;
        var tagline = (await page.Locator(".tagline").BoundingBoxAsync())!;
        var box = (await strip.BoundingBoxAsync())!;
        logo.Height.Should().BeApproximately(plain, 1, $"the logo keeps its full size with a game going at {name}");
        box.Y.Should().BeGreaterThanOrEqualTo(tagline.Y + tagline.Height, $"the strip sits under the logo and its tagline at {name}");
        box.Height.Should().BeLessThanOrEqualTo(80, $"the way back is a slim strip at {name}");
        await Assertions.Expect(page.Locator(".fan")).ToBeVisibleAsync();
        await Assertions.Expect(page.Locator("[data-testid=resume-game]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=forget-game]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=code-join]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await SpanishShould.AssertOneLineAsync(page, "[data-testid=resume-score]");
      }, [(name, width, height)], theme, seatOf: $"/games/{code}/play?playerId={viewer}", touch: false);
    }
  }

  /// <summary>
  /// A new game while one is going asks first (owner): "You're still in game N", RESUME back to the table or START NEW
  /// to carry on with what was tapped, in the Leave game question's look, fully in view on a phone and a desktop.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task AskBeforeStartingANewGameWhileOneIsGoing(string theme)
  {
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    var table = $"/games/{code}/play?playerId={viewer}";

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"01f-landing-resume-ask-{theme}", "/", async page =>
    {
      await page.ClickAsync("[data-testid=play-bots]");
      await Assertions.Expect(page.Locator("[data-testid=resume-ask-title]")).ToHaveTextAsync($"You're still in game {code}");
      await Assertions.Expect(page.Locator("[data-testid=resume-ask-resume]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=resume-ask-new]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=bot-level-sheet]")).ToHaveCountAsync(0);
    }, [Screens.Viewports[0], Screens.Viewports[1]], theme, seatOf: table, touch: false);

    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await SeatBook.RememberIn(context, table);
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=resume-ask-new]");
    await Assertions.Expect(page.Locator("[data-testid=bot-level-Easy]")).ToBeVisibleAsync();
    await page.ClickAsync("[data-testid=bot-level-close]");
    await page.ClickAsync("[data-testid=play-friends]");
    await page.ClickAsync("[data-testid=resume-ask-resume]");
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(Regex.Escape(table) + "$"));
  }

  private async Task<float> LogoHeightAsync(int width, int height, string theme, string? seatOf)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height } });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    if (seatOf is not null)
      await SeatBook.RememberIn(context, seatOf);
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-bots]").WaitForAsync();
    return (await page.Locator("h1.logo").BoundingBoxAsync())!.Height;
  }

  /// <summary>"brass" for a gradient face, "flat" for a plain colour.</summary>
  private static Task<string> FaceOf(ILocator button) =>
    button.EvaluateAsync<string>("b => getComputedStyle(b).backgroundImage.includes('linear-gradient') ? 'brass' : 'flat'");

  private static async Task<int> CreateGameAsync(HttpClient api)
  {
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await api.PostAsync("/api/games", null);
      if (response.StatusCode != HttpStatusCode.Conflict)
      {
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gameId").GetInt32();
      }
    }

    throw new InvalidOperationException("Couldn't create a game.");
  }
}
