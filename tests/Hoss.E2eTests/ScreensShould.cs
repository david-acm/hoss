namespace Hoss.E2eTests;

/// <summary>
/// The screenshot helper leaves no page behind on the server. A page that goes without saying so is kept for three
/// minutes; when its game starts meanwhile, the server tells it to move to the table, waits 60 s for an answer and
/// records two exceptions. The smoke run after each deploy left six lobby pages like that, and the twelve exceptions
/// sent the owner the "server exceptions spike" email.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ScreensShould(HossAppFixture app)
{
  [Fact]
  public async Task LeaveNoPageOpenOnTheServer()
  {
    using var api = app.Api();
    var game = await NewGame.CreateAsync(api);
    var before = app.CircuitIds;
    var opened = new HashSet<string>();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "screens-leave-lobby", $"/games/{game}", async page =>
    {
      await page.Locator("input[placeholder='Your name']").FillAsync("Carol");
      await Assertions.Expect(page.Locator("[data-testid=join-NorthSouth]")).ToBeEnabledAsync();   // only a live page enables it
      opened.UnionWith(app.CircuitIds.Except(before));
    });

    opened.Should().HaveCount(Screens.Viewports.Length, "each page was live on the server while it was captured");
    app.CircuitIds.Intersect(opened).Should().BeEmpty("a captured page says goodbye before its browser closes");
  }
}
