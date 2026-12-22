namespace Hoss.E2eTests;

/// <summary>
/// The title a shared link shows is served with the page (Hoss.Web's LinkPreview); once the page is live its own title
/// takes that one's place, so the tab reads as it always did.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SharedLinkShould(HossAppFixture app)
{
  [Theory]
  [InlineData("/", "Hoss")]
  [InlineData("/privacy", "Hoss · Privacy policy")]
  public async Task HandTheTabToThePagesOwnTitle(string path, string title)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync(path);

    await page.Locator("h1").First.WaitForAsync();
    await Assertions.Expect(page).ToHaveTitleAsync(title);
    await Assertions.Expect(page.Locator("head title")).ToHaveCountAsync(1);
  }
}
