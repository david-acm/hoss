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
public sealed partial class GreetingShould(HossAppFixture app)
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
    var field = page.Locator("input#name");
    for (var tabs = 0; tabs < 20 && !await HasTheFocusAsync(field); tabs++)
      await page.Keyboard.PressAsync("Tab");
    await Assertions.Expect(field).ToBeFocusedAsync();
    await Assertions.Expect(greeting).ToBeHiddenAsync();
    await Assertions.Expect(field).ToHaveValueAsync("Dee");
    await page.Keyboard.PressAsync("ControlOrMeta+a");
    await page.Keyboard.TypeAsync("Ray");
    await page.Keyboard.PressAsync("Tab");
    await page.WaitForFunctionAsync("() => localStorage.getItem('hoss-name') === 'Ray'");

    await page.ReloadAsync();
    await Assertions.Expect(page.Locator("[data-testid=greeting]")).ToContainTextAsync("Ray");
  }

  private static Task<bool> HasTheFocusAsync(ILocator field) => field.EvaluateAsync<bool>("e => e === document.activeElement");

  /// <summary>
  /// Holds back what the page sends the server while <c>window.holdTheServer</c> is on, as a slow line does; letting go
  /// (<c>window.letTheServerHear()</c>) sends it all, in order.
  /// </summary>
  private const string HeldBackServer = """
    (() => {
      const send = WebSocket.prototype.send, held = [];
      WebSocket.prototype.send = function (data) {
        if (window.holdTheServer) held.push([this, data]); else send.call(this, data);
      };
      window.letTheServerHear = () => {
        window.holdTheServer = false;
        for (const [socket, data] of held.splice(0)) send.call(socket, data);
      };
    })();
    """;

  /// <summary>A phone's page, the landing ready to tap, on a line that can be held back.</summary>
  private async Task<IPage> OnAPhoneAsync(IBrowserContext context)
  {
    await context.AddInitScriptAsync(HeldBackServer);
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator(".landing[data-code-watched]").WaitForAsync();
    return page;
  }

  private Task<IBrowserContext> PhoneAsync() => app.Browser.NewContextAsync(new()
  {
    BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true,
  });

  /// <summary>
  /// A phone's browser (iOS Safari above all) opens its keyboard only for a focus that happens in the tap itself, not for
  /// one the server asks for a moment later. Chromium shows no keyboard, so this proves what the keyboard needs: the
  /// field has the focus, in sight, while the server has not heard of the tap yet.
  /// </summary>
  [Fact]
  public async Task OpenTheNameFieldInTheTapItself()
  {
    await using var context = await PhoneAsync();
    await context.AddInitScriptAsync("localStorage.setItem('hoss-name', 'Dee');");
    var page = await OnAPhoneAsync(context);
    var greeting = page.Locator("[data-testid=greeting]");
    await Assertions.Expect(greeting).ToContainTextAsync("Dee");
    await page.EvaluateAsync("window.holdTheServer = true");

    await greeting.TapAsync();

    var field = page.Locator("input#name");
    await Assertions.Expect(field).ToBeFocusedAsync();
    await Assertions.Expect(page.Locator("[data-testid=name-block] .field")).ToHaveCSSAsync("opacity", "1");
    await Assertions.Expect(greeting).ToBeHiddenAsync();
    var before = (await field.BoundingBoxAsync())!;

    // The server catches up: the same field, in the same place, still being typed in.
    await page.EvaluateAsync("window.letTheServerHear()");
    await Assertions.Expect(greeting).ToHaveCountAsync(0);
    await Assertions.Expect(field).ToBeFocusedAsync();
    await Assertions.Expect(field).ToHaveValueAsync("Dee");
    (await field.BoundingBoxAsync())!.Y.Should().BeApproximately(before.Y, 1, "the field does not jump under the finger");
    await page.Keyboard.PressAsync("ControlOrMeta+a");
    await page.Keyboard.TypeAsync("Ray");
    await Assertions.Expect(field).ToHaveValueAsync("Ray");
  }

  // Every animation the name's slide starts, with the page's reading of where the name was on its first frame.
  private const string SlideRecorder = """
    () => {
      window.hossSlides = [];
      document.addEventListener('animationstart', e => {
        const name = document.querySelector('.greeting-name')?.getBoundingClientRect();
        window.hossSlides.push({ name: e.animationName, left: name?.left ?? 0 });
      }, true);
    }
    """;

  /// <summary>Where the tiles are: they must not move under a finger as the field and the line change places.</summary>
  private static async Task<float> TilesTopAsync(IPage page) => (await page.Locator("[data-testid=play-friends]").BoundingBoxAsync())!.Y;

  /// <summary>
  /// A name just typed becomes the welcome as soon as it is submitted (owner): Done puts the keyboard away and the name
  /// slides from the field into the line, and nothing else on the page moves, at any size.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task WelcomeANewNameAsItIsSubmitted(string theme)
  {
    foreach (var (name, width, height) in Screens.Phones)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true,
      });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      var page = await OnAPhoneAsync(context);
      await page.EvaluateAsync("document.fonts.ready");
      await page.EvaluateAsync(SlideRecorder);
      var tiles = await TilesTopAsync(page);
      var field = page.Locator("input#name");
      await field.TapAsync();
      await page.Keyboard.TypeAsync("Dee");

      await page.Keyboard.PressAsync("Enter");

      await Assertions.Expect(field).Not.ToBeFocusedAsync();
      await Assertions.Expect(page.Locator("[data-testid=greeting]")).ToHaveTextAsync("Pull up a chair, Dee.");
      await page.WaitForFunctionAsync("() => window.hossSlides.some(a => a.name.startsWith('name-slide'))");
      await Assertions.Expect(page.Locator("[data-testid=name-block]")).Not.ToHaveAttributeAsync("data-name-motion", "in");
      (await TilesTopAsync(page)).Should().BeApproximately(tiles, .75f, $"the tiles stay put on {name} ({theme})");
    }
  }

  /// <summary>The longest name the game takes keeps the line in the field's height too, so the tiles stay put.</summary>
  [Fact]
  public async Task KeepTheTilesInPlaceForTheLongestName()
  {
    foreach (var (name, width, height) in Screens.Phones)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true,
      });
      var page = await OnAPhoneAsync(context);
      await page.EvaluateAsync("document.fonts.ready");
      var tiles = await TilesTopAsync(page);
      await page.Locator("input#name").FillAsync("Maximiliano Alejandro Guerrero");

      await page.Keyboard.PressAsync("Enter");

      await Assertions.Expect(page.Locator("[data-testid=greeting]")).ToContainTextAsync("Guerrero");
      (await TilesTopAsync(page)).Should().BeApproximately(tiles, .75f, $"the tiles stay put on {name}");
    }
  }

  /// <summary>With reduced motion the line fades in where it stands: the name does not travel.</summary>
  [Fact]
  public async Task WelcomeWithoutTravelForAPlayerWhoAsksForLess()
  {
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, HasTouch = true, IsMobile = true, ReducedMotion = ReducedMotion.Reduce,
    });
    var page = await OnAPhoneAsync(context);
    await page.EvaluateAsync(SlideRecorder);
    await page.Locator("input#name").TapAsync();
    await page.Keyboard.TypeAsync("Dee");

    await page.Keyboard.PressAsync("Enter");

    await page.WaitForFunctionAsync("() => window.hossSlides.some(a => a.name.startsWith('name-fade-in'))");
    (await page.EvaluateAsync<bool>("() => window.hossSlides.some(a => a.name.startsWith('name-slide'))")).Should().BeFalse();
  }

  /// <summary>Passing through the field changes nothing, so nothing plays; a name wiped by mistake comes back.</summary>
  [Fact]
  public async Task BringTheLineBackQuietlyWhenTheNameIsNotChanged()
  {
    await using var context = await PhoneAsync();
    await context.AddInitScriptAsync("localStorage.setItem('hoss-name', 'Dee');");
    var page = await OnAPhoneAsync(context);
    var greeting = page.Locator("[data-testid=greeting]");
    await Assertions.Expect(greeting).ToContainTextAsync("Dee");
    await page.EvaluateAsync(SlideRecorder);

    await greeting.TapAsync();
    await Assertions.Expect(greeting).ToHaveCountAsync(0);
    await page.Keyboard.PressAsync("Enter");
    await Assertions.Expect(greeting).ToContainTextAsync("Dee");

    await greeting.TapAsync();
    await Assertions.Expect(greeting).ToHaveCountAsync(0);
    await page.Keyboard.PressAsync("ControlOrMeta+a");
    await page.Keyboard.PressAsync("Delete");
    await page.Keyboard.PressAsync("Enter");
    await Assertions.Expect(greeting).ToContainTextAsync("Dee");

    (await page.EvaluateAsync<bool>("() => window.hossSlides.some(a => a.name.startsWith('name-'))")).Should().BeFalse();
  }

  /// <summary>
  /// On a slow line the name is typed and Done tapped before the server hears of any of it: what it then answers never
  /// puts the focus (and a phone's keyboard) back in the field.
  /// </summary>
  [Fact]
  public async Task KeepTheKeyboardAwayOnceDoneOnASlowLine()
  {
    await using var context = await PhoneAsync();
    var page = await OnAPhoneAsync(context);
    await page.EvaluateAsync("window.holdTheServer = true");
    var field = page.Locator("input#name");
    await field.TapAsync();
    await Assertions.Expect(field).ToBeFocusedAsync();
    await page.Keyboard.TypeAsync("Dee");
    await page.Keyboard.PressAsync("Enter");
    await page.EvaluateAsync("() => { window.focusedAgain = 0; document.addEventListener('focusin', () => window.focusedAgain++); }");

    await page.EvaluateAsync("window.letTheServerHear()");

    await Assertions.Expect(page.Locator("[data-testid=greeting]")).ToHaveTextAsync("Pull up a chair, Dee.");
    (await page.EvaluateAsync<int>("window.focusedAgain")).Should().Be(0);
  }

  /// <summary>PLAY tapped with the name just typed goes straight in: the welcome never holds it up.</summary>
  [Fact]
  public async Task GoStraightInFromTheNameField()
  {
    await using var context = await PhoneAsync();
    var page = await OnAPhoneAsync(context);
    await page.Locator("input#name").TapAsync();
    await page.Keyboard.TypeAsync("Dee");

    await page.Locator("[data-testid=play-friends]").TapAsync();

    await page.WaitForURLAsync("**/games/*");
  }

  /// <summary>A way in tapped without a name points at the field in the tap too, for the same reason.</summary>
  [Theory]
  [InlineData("play-friends")]
  [InlineData("play-bots")]
  [InlineData("learn-to-play")]
  public async Task AskForTheNameInTheTapItself(string wayIn)
  {
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    await using var context = await PhoneAsync();
    var page = await OnAPhoneAsync(context);
    await page.EvaluateAsync("window.holdTheServer = true");

    await page.Locator($"[data-testid={wayIn}]").TapAsync();

    var field = page.Locator("input#name");
    await Assertions.Expect(field).ToBeFocusedAsync();
    await Assertions.Expect(page.Locator("[data-testid=name-first]")).ToHaveCountAsync(0);   // the server has not heard

    await page.EvaluateAsync("window.letTheServerHear()");
    await Assertions.Expect(page.Locator("[data-testid=name-first]")).ToBeVisibleAsync();
    await Assertions.Expect(field).ToBeFocusedAsync();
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
      .SelectMany(part => Enumerable.Range(0, words.At(part).Count).Select(i => words.At(part)[i](LongName)))
      .Append(words.Welcome(LongName))
      .MaxBy(line => line.Length)!;

  /// <summary>A game this device has a seat in (its table's address), so the landing page shows the way back.</summary>
  private async Task<string> SeatedAsync()
  {
    using var api = app.Api();
    var code = await NewGame.CreateAsync(api);
    using var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = LongName, team = "NorthSouth" });
    var player = (await joined.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("playerId").GetInt32();
    return $"/games/{code}/play?playerId={player}";
  }

  /// <summary>
  /// On a phone, the name field the greeting opens stays above the on-screen keyboard while it is typed in (the owner, reviewing the landing page),
  /// in both themes.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepTheNameFieldAboveTheKeyboard(string theme)
  {
    foreach (var (name, width, height, above, resized) in OnScreenKeyboard.Phones)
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
      await OnScreenKeyboard.AssertAboveAsync(page, above, resized, $"32-landing-name-keyboard-{theme}-{name}", "input#name");
    }
  }
}
