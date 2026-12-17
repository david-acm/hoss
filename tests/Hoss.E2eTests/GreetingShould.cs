using System.Net.Http.Json;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.Ui.Text;

namespace Hoss.E2eTests;

/// <summary>
/// The landing page's greeting to a name this device remembers (owner), in a real browser: it stands in the name
/// field's place, the keyboard reaches it and opens the field again, and a changed name is the one greeted next time.
/// The longest line, with a long name, fits whole with no scroll at every size, both themes, English and Spanish, with
/// and without the way back to a game.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class GreetingShould(HossAppFixture app)
{
  private const string LongName = "Maximiliana";

  private static readonly (string Name, int Width, int Height)[] Sizes = [.. Screens.Viewports, .. Screens.Phones];

  private static readonly (string Name, int Width, int Height)[] Island = [("iphone-island", 393, 852)];

  [Fact]
  public async Task OpenTheNameFieldFromTheKeyboardAndGreetTheNewName()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.EvaluateAsync("localStorage.setItem('hoss-name', 'Dee')");
    await page.ReloadAsync();

    var greeting = page.Locator("[data-testid=greeting]");
    await Assertions.Expect(greeting).ToContainTextAsync("Dee");
    await Assertions.Expect(page.Locator("input#name")).ToHaveCountAsync(0);
    await greeting.FocusAsync();
    await page.Keyboard.PressAsync("Enter");

    var field = page.Locator("input#name");
    await Assertions.Expect(field).ToBeFocusedAsync();
    await Assertions.Expect(field).ToHaveValueAsync("Dee");
    await page.Keyboard.PressAsync("ControlOrMeta+a");
    await page.Keyboard.TypeAsync("Ray");
    await page.Keyboard.PressAsync("Tab");
    await page.WaitForFunctionAsync("localStorage.getItem('hoss-name') === 'Ray'");

    await page.ReloadAsync();
    await Assertions.Expect(page.Locator("[data-testid=greeting]")).ToContainTextAsync("Ray");
  }

  [Theory]
  [InlineData("wood", "en")]
  [InlineData("neon", "en")]
  [InlineData("wood", "es")]
  [InlineData("neon", "es")]
  public async Task FitTheLongestGreetingWithoutScrolling(string theme, string language)
  {
    using var spanish = language == "es" ? app.WithFeature(HossFeatures.Spanish) : null;
    var storage = new Dictionary<string, string> { [PlayerMemory.NameKey] = LongName };
    if (language == "es")
      storage["hoss-settings"] = """{"language":"es"}""";
    var longest = Longest(Words.For(LanguageChoice.FromTag(language)!.Value).Landing.Greetings);

    async Task Greeted(IPage page)
    {
      var greeting = page.Locator("[data-testid=greeting]");
      await Assertions.Expect(greeting).ToContainTextAsync(LongName);
      // The line the page picked is any of them: measure the longest one in its place.
      await greeting.Locator(".greeting-text").EvaluateAsync("(e, line) => e.textContent = line", longest);
      var text = greeting.Locator(".greeting-text");
      (await text.EvaluateAsync<bool>("e => e.scrollWidth <= e.clientWidth && e.scrollHeight <= e.clientHeight + 1"))
        .Should().BeTrue($"\"{longest}\" shows whole at {page.ViewportSize!.Width}x{page.ViewportSize.Height}");
      await Assertions.Expect(greeting).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("input#code")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    var step = $"31-landing-greeting-{theme}-{language}";
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, "/", Greeted, Sizes, theme, storage);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, step, "/", Greeted, Island, theme, storage,
      safeArea: Screens.SafeArea.DynamicIsland);

    var seat = await SeatedAsync();
    async Task Resuming(IPage page)
    {
      await Assertions.Expect(page.Locator("[data-testid=resume-strip]")).ToBeVisibleAsync();
      await Greeted(page);
    }

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"{step}-resume", "/", Resuming, Sizes, theme, storage, seatOf: seat);
    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"{step}-resume", "/", Resuming, Island, theme, storage, seatOf: seat,
      safeArea: Screens.SafeArea.DynamicIsland);
  }

  /// <summary>The longest greeting with <see cref="LongName"/>, at any time of day.</summary>
  private static string Longest(GreetingWords words) =>
    Enum.GetValues<DayPart>()
      .SelectMany(part => Enumerable.Range(0, words.At(part).Count).Select(i => new Greeting(part, i).For(words, LongName)))
      .MaxBy(line => line.Length)!;

  /// <summary>A game this device has a seat in (its table's address), so the landing page shows the way back.</summary>
  private async Task<string> SeatedAsync()
  {
    using var api = app.Api();
    using var created = await api.PostAsync("/api/games", null);
    var code = (await created.Content.ReadFromJsonAsync<CreateGameResponse>())!.GameId;
    using var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = LongName, team = "NorthSouth" });
    var player = (await joined.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("playerId").GetInt32();
    return $"/games/{code}/play?playerId={player}";
  }

  /// <summary>
  /// On a phone, the name field the greeting opens stays above the on-screen keyboard while it is typed in (owner, #276),
  /// in both themes.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepTheNameFieldAboveTheKeyboard(string theme)
  {
    foreach (var (name, width, height, above) in OnScreenKeyboard.Phones)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true,
      });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); localStorage.setItem('hoss-name', 'Dee');");
      var page = await context.NewPageAsync();
      await page.GotoAsync("/");

      await page.Locator("[data-testid=greeting]").TapAsync();

      var field = page.Locator("input#name");
      await Assertions.Expect(field).ToBeFocusedAsync();
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeHiddenAsync();
      await OnScreenKeyboard.AssertAboveAsync(page, above, $"32-landing-name-keyboard-{theme}-{name}", "input#name");
    }
  }
}
