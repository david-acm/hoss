namespace Hoss.E2eTests;

/// <summary>
/// A new browser at <c>/</c>, whichever way the site greets it: with the TapAndSee flag on (dev, or a live site once it is
/// switched on) a new player starts on the first game, so this says they know how to play, as one would.
/// </summary>
internal static class FirstVisits
{
  /// <summary>Waits for the landing page, past the first game's first screen when that opens instead.</summary>
  internal static async Task ReachTheLandingAsync(this IPage page)
  {
    var know = page.Locator("[data-testid=i-know-how]");
    var landing = page.Locator("[data-testid=play-bots]");
    await Assertions.Expect(know.Or(landing)).ToBeVisibleAsync(new() { Timeout = 30_000 });
    if (await know.IsVisibleAsync())
      await know.ClickAsync();
    await Assertions.Expect(landing).ToBeVisibleAsync(new() { Timeout = 15_000 });
  }
}
