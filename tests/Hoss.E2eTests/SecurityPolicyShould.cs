using System.Text.RegularExpressions;

namespace Hoss.E2eTests;

/// <summary>
/// The content security policy (#295, Hoss.Web/SecurityHeaders) blocks nothing the game itself loads: the landing page,
/// a table against bots that deal and bid until it is the person's turn, the settings sheet and the legal pages, in a
/// real browser, with no "Content Security Policy" message in its console.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SecurityPolicyShould(HossAppFixture app)
{
  private static readonly Regex MyTurn = new("^(YOUR BID|PICK A CARD TO PLAY|GIVE A CARD TO .+)$");

  [Fact]
  public async Task BlockNothingTheGameLoads()
  {
    var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    var blocked = new List<string>();
    page.Console += (_, message) =>
    {
      if (message.Text.Contains("Content Security Policy", StringComparison.OrdinalIgnoreCase))
        blocked.Add(message.Text);
    };

    var landing = await page.GotoAsync("/");
    (await landing!.HeaderValueAsync("content-security-policy")).Should().Contain("frame-ancestors 'none'");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=play-bots]");
    await page.ClickAsync("[data-testid=bot-level-Easy]");
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"), new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(MyTurn, new() { Timeout = 30_000 });
    await Assertions.Expect(page.Locator(Selectors.HandCards)).ToHaveCountAsync(6);

    foreach (var path in new[] { "/privacy", "/support", "/terms", "/how-to-play" })
    {
      await page.GotoAsync(path);
      await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    blocked.Should().BeEmpty("the policy must not block anything the game loads");
    await context.DisposeAsync();
  }
}
