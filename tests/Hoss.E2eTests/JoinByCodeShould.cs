using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Hoss.Features.CreateGame;

namespace Hoss.E2eTests;

/// <summary>
/// The landing page's GOT A CODE? field in a real browser (owner, landing 1 of 5): a code joins as its sixth digit is
/// typed, a wrong code says so under the field and the page stays, and the name a device sat down under is there the
/// next time. Screenshots of the field and its error at every size, both themes, without scrolling.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class JoinByCodeShould(HossAppFixture app)
{
  private static readonly (string Name, int Width, int Height)[] Sizes = [.. Screens.Viewports, .. Screens.Phones];

  private async Task<int> OpenGameAsync()
  {
    using var api = app.Api();
    using var response = await api.PostAsync("/api/games", null);
    response.EnsureSuccessStatusCode();
    return (await response.Content.ReadFromJsonAsync<CreateGameResponse>())!.GameId;
  }

  [Fact]
  public async Task OpenTheLobbyAsTheSixthDigitIsTypedAndRememberTheName()
  {
    var code = await OpenGameAsync();
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Bea");

    await page.Locator("#code").PressSequentiallyAsync(code.ToString()[..5]);
    await Assertions.Expect(page).ToHaveURLAsync(new Regex("/$"));
    await page.Locator("#code").PressSequentiallyAsync(code.ToString()[5..]);

    await page.WaitForURLAsync($"**/games/{code}");
    await Assertions.Expect(page.Locator("[data-testid=game-code]")).ToHaveTextAsync(code.ToString());
    await page.ClickAsync("[data-testid=join-NorthSouth]");
    await Assertions.Expect(page.Locator("[data-testid=seat-0]")).ToContainTextAsync("Bea (you)");
    // The seat shows before the join is done: the lobby then writes the seat and the name to this browser, and only
    // then puts the player id in the address. Leaving earlier would cut those writes off.
    await Assertions.Expect(page).ToHaveURLAsync(new Regex($"/games/{code}\\?playerId=\\d+$"));

    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=greeting]")).ToContainTextAsync("Bea");   // in the name field's place
    await page.ClickAsync("[data-testid=greeting]");
    await Assertions.Expect(page.Locator("input[placeholder='Your name']")).ToHaveValueAsync("Bea");
  }

  [Fact]
  public async Task SayAWrongCodeUnderTheFieldAndStay()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");

    await page.Locator("#code").PressSequentiallyAsync("100000");

    await Assertions.Expect(page.Locator("[data-testid=code-error]")).ToHaveTextAsync("No game 100000. Check the code.");
    await Assertions.Expect(page).ToHaveURLAsync(new Regex("/$"));
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public Task FitTheCodeFieldAndItsErrorWithoutScrolling(string theme) =>
    Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"30-landing-code-error-{theme}", "/", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Alexandra");
      await page.Locator("#code").PressSequentiallyAsync("100000");
      await Assertions.Expect(page.Locator("[data-testid=code-error]")).ToBeVisibleAsync();
      await page.Locator("#code").BlurAsync();   // the whole page again, the error kept (typing: KeepTheCodeFieldAndItsErrorAboveTheKeyboard)
      await Assertions.Expect(page.Locator("[data-testid=code-error]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("#code")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, Sizes, theme);

  /// <summary>
  /// On a phone, while the code is typed, the page keeps only the sign and the field (the owner, reviewing the landing page): the field and a
  /// wrong code's error stay above the on-screen keyboard, without a scroll, in both themes.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepTheCodeFieldAndItsErrorAboveTheKeyboard(string theme)
  {
    foreach (var (name, width, height, above, resized) in OnScreenKeyboard.Phones)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true,
      });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      var page = await context.NewPageAsync();
      await page.GotoAsync("/");

      await page.Locator("#code").TapAsync();
      await page.Locator("#code").PressSequentiallyAsync("100000");

      await Assertions.Expect(page.Locator("[data-testid=code-error]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeHiddenAsync();
      await OnScreenKeyboard.AssertAboveAsync(page, above, resized, $"32-landing-code-keyboard-{theme}-{name}", "#code", "[data-testid=code-error]");

      await page.Locator("#code").BlurAsync();
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeVisibleAsync();
    }
  }

  /// <summary>
  /// The owner's iPhone: the tap on GOT A CODE? panned the page up to keep the field above the keyboard, the field then
  /// moved up under the sign, and the screen showed bare wood until it was scrolled back. Now the field rises to just
  /// below the sign and the page is back at its top: the field is in sight above the keyboard and there is nothing to
  /// scroll. Done or a tap elsewhere puts the landing back as it was.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task MoveTheCodeFieldBelowTheSignInSightAboveAnIphoneKeyboard(string theme)
  {
    foreach (var (name, width, height, above, _) in OnScreenKeyboard.Phones)
    {
      await using var context = await app.Browser.NewContextAsync(new()
      {
        BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true,
      });
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
      await OnScreenKeyboard.PanLikeIosAsync(context, height, above);
      var page = await context.NewPageAsync();
      await page.GotoAsync("/");
      var place = (await page.Locator("[data-testid=code-join]").BoundingBoxAsync())!;

      await page.Locator("#code").TapAsync();

      await Assertions.Expect(page.Locator(".landing.typing-code")).ToHaveCountAsync(1);
      await OnScreenKeyboard.AssertInSightAsync(page, above, $"{theme} {name}", "[data-testid=code-join]", "#code");
      var top = (await page.Locator("[data-testid=code-join]").BoundingBoxAsync())!;
      top.Y.Should().BeLessThan(place.Y, $"the field moves up towards the sign at {theme} {name}");
      (await page.EvaluateAsync<int>($"document.documentElement.scrollHeight - ({OnScreenKeyboard.PanHeight})")).Should()
        .BeLessThanOrEqualTo(height, $"the page is no taller than the screen while the code is typed at {theme} {name}");
      await OnScreenKeyboard.ShowAsync(page, above, $"33-landing-code-panned-{theme}-{name}");

      await page.Locator("#code").BlurAsync();
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator(".landing.typing-code")).ToHaveCountAsync(0);
    }
  }

  /// <summary>
  /// The owner's ask: the field is moved, not swapped. It rises from where it was to its place below the sign (a frame
  /// halfway, both themes), and settles back down as it lets go; with reduced motion it fades in place instead.
  /// </summary>
  [Theory]
  [InlineData("wood", ReducedMotion.NoPreference, "transform")]
  [InlineData("neon", ReducedMotion.NoPreference, "transform")]
  [InlineData("wood", ReducedMotion.Reduce, "opacity")]
  public async Task MoveTheCodeFieldUpBelowTheSignAndBack(string theme, ReducedMotion motion, string moves)
  {
    var (name, width, height, above, _) = OnScreenKeyboard.Phones[0];
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true, IsMobile = true,
      ReducedMotion = motion,
    });
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    await context.AddInitScriptAsync(RecordMotions);
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await page.Locator(".landing[data-code-watched]").WaitForAsync();   // the move is ready (hoss-code-field.js)

    await page.Locator("#code").TapAsync();

    (await MotionOfTheFieldAsync(page, 0)).Should().StartWith("up:").And.Contain(moves).And.NotContain(moves == "opacity" ? "transform" : "opacity");
    if (motion == ReducedMotion.NoPreference)
    {
      await page.EvaluateAsync("document.querySelector('.code-join').getAnimations().forEach(a => { a.pause(); a.currentTime = a.effect.getTiming().duration * .4; })");
      await page.ScreenshotAsync(new() { Path = Path.Combine(Screens.Directory, $"34-landing-code-rising-{theme}-{name}.png") });
      await page.EvaluateAsync("document.querySelector('.code-join').getAnimations().forEach(a => a.finish())");
    }
    await OnScreenKeyboard.AssertInSightAsync(page, above, $"{theme} {name}", "#code");

    await page.Locator("#code").BlurAsync();

    (await MotionOfTheFieldAsync(page, 1)).Should().StartWith("back:").And.Contain(moves);
    await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeVisibleAsync();
  }

  /// <summary>Notes each motion of the code field as it starts: which way and the properties it animates.</summary>
  private const string RecordMotions = """
    window.codeMotions = [];
    document.addEventListener('animationstart', e => {
      if (!e.target.classList.contains('code-join')) return;
      const keys = e.target.getAnimations().flatMap(a => a.effect.getKeyframes()).flatMap(k => Object.keys(k))
        .filter(k => !['offset', 'easing', 'composite', 'computedOffset'].includes(k));
      window.codeMotions.push(`${e.target.closest('.landing').dataset.codeMotion}: ${keys.join(' ')}`);
    }, true);
    """;

  /// <summary>The code field's motion number <paramref name="index"/> (0 the first), once it has started.</summary>
  private static async Task<string> MotionOfTheFieldAsync(IPage page, int index)
  {
    var motion = await page.WaitForFunctionAsync("i => window.codeMotions[i]", index, new() { Timeout = 5000 });
    return await motion.JsonValueAsync<string>();
  }

  [Fact]
  public async Task LeaveADesktopLandingAsItIsWhileTheCodeIsTyped()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 1280, Height = 800 } });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");

    await page.Locator("#code").ClickAsync();
    await page.Locator("#code").PressSequentiallyAsync("100");

    await Assertions.Expect(page.Locator(".landing.typing-code")).ToHaveCountAsync(1);
    await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=play-friends]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeVisibleAsync();
  }
}
