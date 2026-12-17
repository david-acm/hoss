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
      await Assertions.Expect(page.Locator("[data-testid=code-error]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("#code")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=legal-links]")).ToBeInViewportAsync(new() { Ratio = 1 });
    }, Sizes, theme);
}
