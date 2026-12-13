using System.Net.Http.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The owner's feedback inbox in a real browser: opened once with the key in the URL fragment (never sent to the
/// server), which the page keeps for the tab and wipes from the address bar. Captured in both themes at the three
/// viewports; it is not a game screen, so it may scroll.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class FeedbackInboxShould(HossAppFixture app)
{
  private static readonly string[] Themes = ["wood", "neon"];

  [Fact]
  public async Task OpenWithTheKeyKeepItForTheTabAndForgetItInTheAddressBar()
  {
    await SubmitAsync(new { message = "e2e: the inbox opens", category = "Idea" });
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();

    await page.GotoAsync($"/feedback-inbox#key={HossAppFixture.InboxKey}");

    await page.Locator("[data-testid=inbox-note]").First.WaitForAsync();
    page.Url.Should().NotContain(HossAppFixture.InboxKey, "the key leaves the address bar (and so the history) at once");
    await page.ReloadAsync();
    await page.Locator("[data-testid=inbox-note]").First.WaitForAsync();
  }

  [Fact]
  public async Task LookLikeAMissingPageWithoutTheKey()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();

    await page.GotoAsync("/feedback-inbox#key=a-wrong-key-that-is-long-enough-0123456789");

    await Assertions.Expect(page.Locator("[data-testid=not-found]")).ToHaveTextAsync("Nothing here.");
    (await page.Locator("[data-testid=feedback-inbox]").CountAsync()).Should().Be(0);
  }

  [Fact]
  public async Task CaptureTheInboxInBothThemes()
  {
    await SubmitAsync(new
    {
      message = "Other: the wooden table is lovely, but the neon theme could use a quieter background.",
      category = "Other", page = "/", theme = "neon", viewport = "1920x1080",
      userAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0",
    });
    await SubmitAsync(new
    {
      message = "Let me sort my hand by suit.", category = "Idea", page = "/games/123456/play", gameId = 123456,
      stage = "Playing", theme = "wood", viewport = "1280x800",
      userAgent = "Mozilla/5.0 (Macintosh; Intel Mac OS X 10.15; rv:133.0) Gecko/20100101 Firefox/133.0",
    });
    await SubmitAsync(new
    {
      message = "The bid pad is hard to reach with one thumb.", category = "Bug", page = "/games/654321/play", gameId = 654321,
      stage = "Bidding", theme = "wood", viewport = "390x844",
      userAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.1 Mobile/15E148 Safari/604.1",
    });

    Directory.CreateDirectory(Screens.Directory);
    foreach (var theme in Themes)
      foreach (var (name, width, height) in Screens.Viewports)
      {
        await using var context = await app.Browser.NewContextAsync(new()
        {
          BaseURL = app.BaseUrl,
          ViewportSize = new() { Width = width, Height = height },
        });
        await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
        var page = await context.NewPageAsync();
        await page.GotoAsync($"/feedback-inbox#key={HossAppFixture.InboxKey}");
        await page.Locator("[data-testid=inbox-note]").First.WaitForAsync();

        var file = Path.Combine(Screens.Directory, $"11-feedback-inbox-{theme}-{name}.png");
        await page.ScreenshotAsync(new() { Path = file, FullPage = true, Animations = ScreenshotAnimations.Disabled });
        (await page.EvaluateAsync<bool>("() => document.documentElement.scrollWidth > innerWidth"))
          .Should().BeFalse($"the inbox must not scroll sideways at {name} ({theme})");
      }
  }

  private async Task SubmitAsync(object feedback)
  {
    using var api = app.Api();
    using var response = await api.PostAsJsonAsync("/api/feedback", feedback);
    response.EnsureSuccessStatusCode();
  }
}
