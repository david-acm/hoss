using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>
/// LEARN TO PLAY in a real browser, with the LearnMode flag on: the landing page's quiet link deals an Easy bot table as
/// a lesson, and the coach's bubbles follow the hand as it actually goes (the deck is seeded, the bots are not), one at a
/// time, until the score; PLAY ON then leaves a normal game. Every bubble is saved at the three viewports, none scrolls.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class LearnToPlayShould(HossAppFixture app)
{
  private static readonly Regex Lesson = new(@"/games/\d+/play\?playerId=\d+&learn=true$");

  [Fact]
  public async Task OfferTheLessonAsAQuietLinkOnTheLandingPageWithoutScrolling()
  {
    using var flags = app.FlagsOn(HossFeatures.LearnMode);

    foreach (var (step, viewports) in new[] { ("60-learn-landing", Screens.Viewports), ("60-learn-landing-phone", Screens.Phones[..1]) })
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, step, "/", async page =>
      {
        await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
        await Assertions.Expect(page.Locator("[data-testid=learn-to-play]")).ToBeInViewportAsync(new() { Ratio = 1 });
        await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeInViewportAsync(new() { Ratio = 1 });
      }, viewports: viewports);
  }

  [Fact]
  public async Task OfferNoLessonWithTheFlagOff()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    var page = await context.NewPageAsync();
    await page.GotoAsync("/");
    await Assertions.Expect(page.Locator("[data-testid=play-bots]")).ToBeVisibleAsync();

    await Assertions.Expect(page.Locator("[data-testid=learn-to-play]")).ToHaveCountAsync(0);
  }

  [Theory]
  [InlineData("mobile")]
  [InlineData("medium")]
  [InlineData("large")]
  public async Task CoachTheLessonHandOneIdeaAtATimeUntilTheScore(string viewport)
  {
    using var flags = app.FlagsOn(HossFeatures.LearnMode, HossFeatures.BidHint);
    var (_, width, height) = Screens.Viewports.Single(v => v.Name == viewport);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
    });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");

    await page.ClickAsync("[data-testid=learn-to-play]");
    await Assertions.Expect(page).ToHaveURLAsync(Lesson, new() { Timeout = 15_000 });

    var taught = new List<string>();
    for (var look = 0; !taught.Contains("SCORING"); look++)
    {
      look.Should().BeLessThan(300, $"the lesson reaches the score (taught so far: {string.Join(", ", taught)})");
      await Assertions.Expect(page.Locator("[data-testid=coach-skip]")).ToBeVisibleAsync();   // SKIP is always there

      var tip = page.Locator("[data-testid=coach-tip]");
      if (await tip.IsVisibleAsync())
      {
        var title = (await page.Locator("[data-testid=coach-title]").TextContentAsync())!.Trim();
        if (!taught.Contains(title))
        {
          taught.Add(title);
          await SaveAsync(page, $"61-learn-{taught.Count}-{Slug(title)}", viewport, width, height);
        }
        if (title != "SCORING")
        {
          await page.ClickAsync("[data-testid=coach-ok]");
          // Gone (or the next idea) before looking again, so a bubble on its way out is never read twice.
          await Assertions.Expect(page.Locator($"[data-testid=coach-tip][data-tip]:has([data-testid=coach-title]:text-is('{title}'))")).ToHaveCountAsync(0);
        }
        continue;
      }

      await MakeMyMoveAsync(page);
    }

    taught.Should().StartWith("BIDDING").And.Contain("THE BARS").And.EndWith("SCORING");
    await Assertions.Expect(page.Locator("[data-testid=coach-text]")).ToContainTextAsync("Only the bidding team scores");

    await page.ClickAsync("[data-testid=coach-ok]");   // PLAY ON

    await Assertions.Expect(page.Locator("[data-testid=coach]")).ToHaveCountAsync(0);
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
  }

  /// <summary>The learner's own move, if it is theirs: pass every bid, play the first card they may, give any card asked for.</summary>
  private static async Task MakeMyMoveAsync(IPage page)
  {
    var status = (await page.Locator("[data-testid=status]").TextContentAsync() ?? "").Trim();
    try
    {
      if (status == "YOUR BID")
      {
        var pass = page.Locator("[data-testid=bid-Pass]");
        await (await pass.IsEnabledAsync() ? pass : page.Locator("[data-testid=bid-pad] button:not([disabled])").First).ClickAsync(new() { Timeout = 2_000 });
      }
      else if (status == "PICK A CARD TO PLAY")
      {
        await page.Locator("[data-testid=hand] button[data-state=normal]").First.ClickAsync(new() { Timeout = 2_000 });
        await page.Locator("[data-testid=play]").ClickAsync(new() { Timeout = 2_000 });
      }
      else if (status.StartsWith("GIVE A CARD TO", StringComparison.Ordinal))
      {
        await page.Locator("[data-testid=hand] button[data-state=normal]").First.ClickAsync(new() { Timeout = 2_000 });
        await page.Locator("[data-testid=give]").ClickAsync(new() { Timeout = 2_000 });
      }
      else
      {
        await page.WaitForFunctionAsync(NextMoment, null, new() { Timeout = 30_000 });   // the bots' move
      }
    }
    catch (TimeoutException)
    {
      // The table moved on (a coach bubble arrived, or the move went by): look again.
    }
  }

  /// <summary>A coach bubble is up, or it is the learner's move.</summary>
  private const string NextMoment = """
    () => !!document.querySelector('[data-testid=coach-tip]')
      || /^(YOUR BID|PICK A CARD TO PLAY|GIVE A CARD TO)/.test(document.querySelector('[data-testid=status]')?.textContent.trim() ?? '')
    """;

  private static async Task SaveAsync(IPage page, string step, string viewport, int width, int height)
  {
    Directory.CreateDirectory(Screens.Directory);
    var png = await page.ScreenshotAsync(new()
    {
      Path = Path.Combine(Screens.Directory, $"{step}-{viewport}.png"),
      FullPage = true,
      Animations = ScreenshotAnimations.Disabled,
    });
    BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)).Should().Be(height, $"{step} must not scroll vertically at {viewport}");
    BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)).Should().Be(width, $"{step} must not scroll horizontally at {viewport}");
  }

  private static string Slug(string title) => title.ToLowerInvariant().Replace(' ', '-');
}
