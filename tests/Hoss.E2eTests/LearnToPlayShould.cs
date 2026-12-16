using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>
/// LEARN TO PLAY in a real browser, with the LearnMode flag on: the landing page's quiet link deals an Easy bot table as
/// a lesson with the learner as the first dealer, and the coach's steps follow the hand as it actually goes (the deck is
/// seeded, the bots are not), one at a time, until the score: info steps on GOT IT / NEXT, action steps by making the
/// move they light up. PLAY ON then leaves a normal game. Every step is saved at each viewport, none scrolls, and none
/// covers the felt, the status line or the hand; the trump ladder shows in two steps.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class LearnToPlayShould(HossAppFixture app)
{
  private static readonly Regex Lesson = new(@"/games/\d+/play\?playerId=\d+&learn=true$");

  [Fact]
  public async Task OfferTheLessonAsAQuietLinkOnTheLandingPageWithoutScrolling()
  {
    using var learn = app.WithFeature(HossFeatures.LearnMode);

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
  [InlineData("se-safari")]
  public async Task CoachTheLessonHandOneIdeaAtATimeUntilTheScore(string viewport)
  {
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    using var hint = app.WithFeature(HossFeatures.BidHint);
    var (_, width, height) = Screens.Viewports.Concat(Screens.Phones).Single(v => v.Name == viewport);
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
          await SaveAsync(page, $"61-learn-{taught.Count:00}-{Slug(title)}", viewport, width, height);
          await AssertClearOfThePlayAsync(page, title, viewport);
        }
        if (title == "SCORING")
          continue;
        if (await page.Locator("[data-testid=coach-ok]").IsVisibleAsync())
          await page.ClickAsync("[data-testid=coach-ok]");   // an info step: GOT IT or NEXT
        else
          await FollowTheSuggestionAsync(page);              // an action step: the move it lights up
        // Gone (or the next step) before looking again, so a step on its way out is never read twice.
        await WaitForAsync(page, $"() => !document.querySelector('[data-testid=coach-tip]') || document.querySelector('[data-testid=coach-title]').textContent.trim() !== {System.Text.Json.JsonSerializer.Serialize(title)}");
        continue;
      }

      await MakeMyMoveAsync(page);
    }

    taught.Should().StartWith(["YOUR TABLE", "DEAL"]).And.Contain("YOUR BID").And.Contain("THE OTHER SUITS").And.EndWith("SCORING");
    taught.Should().Contain(t => t.StartsWith("TRUMP IS ", StringComparison.Ordinal), "the trump ladder's first part");
    taught.IndexOf("THE OTHER SUITS").Should().Be(taught.FindIndex(t => t.StartsWith("TRUMP IS ", StringComparison.Ordinal)) + 1, "NEXT leads from the trump ladder to the other suits");
    await Assertions.Expect(page.Locator("[data-testid=coach-text]")).ToContainTextAsync("Only the bidders score");

    await page.ClickAsync("[data-testid=coach-ok]");   // PLAY ON

    await Assertions.Expect(page.Locator("[data-testid=coach]")).ToHaveCountAsync(0);
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
  }

  [Fact]
  public async Task ShowTheTrumpLadderInTwoSteps()
  {
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 } });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=learn-to-play]");
    await Assertions.Expect(page).ToHaveURLAsync(Lesson, new() { Timeout = 15_000 });

    for (var look = 0; !await page.Locator("[data-testid=coach-ladder]").IsVisibleAsync(); look++)
    {
      look.Should().BeLessThan(300, "the lesson reaches the trump ladder");
      if (await page.Locator("[data-testid=coach-tip] [data-testid=coach-ok]").IsVisibleAsync())
        await page.ClickAsync("[data-testid=coach-ok]");
      else if (await page.Locator("[data-testid=coach-tip]").IsVisibleAsync())
        await FollowTheSuggestionAsync(page);
      else
        await MakeMyMoveAsync(page);
    }

    // The ladder's two parts (the WebTests prove the bots wait meanwhile: LessonHoldShould).
    await Assertions.Expect(page.Locator("[data-testid=coach-ladder][data-part=Trump]")).ToBeVisibleAsync();
    await SaveAsync(page, "62-learn-ladder-trump", "mobile", 390, 844);
    await page.ClickAsync("[data-testid=coach-ok]");   // NEXT
    await Assertions.Expect(page.Locator("[data-testid=coach-ladder][data-part=OtherSuits]")).ToBeVisibleAsync();
    await page.ClickAsync("[data-testid=coach-ok]");   // GOT IT
    await Assertions.Expect(page.Locator("[data-testid=coach-ladder]")).ToHaveCountAsync(0);
  }

  /// <summary>An action step lights up one move: make it (a suit is then confirmed, a card then played).</summary>
  private static async Task FollowTheSuggestionAsync(IPage page)
  {
    try
    {
      var focus = page.Locator("[data-coach=focus]").First;
      var id = await focus.GetAttributeAsync("data-testid", new() { Timeout = 2_000 }) ?? "";
      await focus.ClickAsync(new() { Timeout = 2_000 });
      if (id.StartsWith("trump-suit-", StringComparison.Ordinal))
        await page.Locator("[data-testid=confirm-trump]").ClickAsync(new() { Timeout = 2_000 });
      else if (id.StartsWith("card-", StringComparison.Ordinal))
        await page.Locator("[data-testid=play]").ClickAsync(new() { Timeout = 2_000 });
    }
    catch (TimeoutException)
    {
      // The table moved on meanwhile: look again.
    }
  }

  private static async Task WaitForAsync(IPage page, string condition)
  {
    try
    {
      await page.WaitForFunctionAsync(condition, null, new() { Timeout = 10_000 });
    }
    catch (TimeoutException)
    {
      // Still the same step (the move went by unanswered): the loop looks again.
    }
  }

  /// <summary>The learner's own move, if it is theirs: pass every bid, play the first card they may, give any card asked for.</summary>
  private static async Task MakeMyMoveAsync(IPage page)
  {
    var status = (await page.Locator("[data-testid=status]").TextContentAsync() ?? "").Trim();
    try
    {
      if (await page.Locator("[data-testid=next-hand]:not([disabled])").IsVisibleAsync())
      {
        await page.Locator("[data-testid=next-hand]").ClickAsync(new() { Timeout = 2_000 });   // the hand summary: CONTINUE
      }
      else if (await page.Locator("[data-testid=deal]:not([disabled])").IsVisibleAsync())
      {
        await page.Locator("[data-testid=deal]").ClickAsync(new() { Timeout = 2_000 });
      }
      else if (status == "NAME TRUMP")
      {
        await page.Locator("[data-testid^=trump-suit-]").First.ClickAsync(new() { Timeout = 2_000 });
        await page.Locator("[data-testid=confirm-trump]").ClickAsync(new() { Timeout = 2_000 });
      }
      else if (status == "YOUR BID")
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

  /// <summary>
  /// Where the coach sits (owner, 2026-12-16): its own row between the felt and your name, or the side panel's top on a
  /// desktop, so it covers nothing of the felt, the status line or the hand; its buttons tappable. Answers what it
  /// overlaps, and whether each button is the topmost thing at its centre.
  /// </summary>
  private const string BubbleOverlaps = """
    () => {
      const bubble = document.querySelector('[data-testid=coach-tip]').getBoundingClientRect();
      const hits = r => r.width > 1 && r.height > 1 && r.left < bubble.right - .5 && r.right > bubble.left + .5
        && r.top < bubble.bottom - .5 && r.bottom > bubble.top + .5;
      const covered = [];
      for (const e of document.querySelectorAll('[data-testid=table], [data-testid=status], [data-testid=hand], .actions button'))
        if (hits(e.getBoundingClientRect())) covered.push(e.dataset.testid ?? e.className);
      const tappable = ['coach-ok', 'coach-skip'].filter(id => {
        const b = document.querySelector(`[data-testid=coach-tip] [data-testid=${id}]`);
        if (!b) return false;
        const r = b.getBoundingClientRect();
        const top = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        return top && top.closest(`[data-testid=${id}]`);
      });
      const buttons = ['coach-ok', 'coach-skip'].filter(id => document.querySelector(`[data-testid=coach-tip] [data-testid=${id}]`));
      const inView = bubble.top >= -.5 && bubble.bottom <= innerHeight + .5 && bubble.left >= -.5 && bubble.right <= innerWidth + .5;
      return { covered, tappable, buttons, inView, where: `bubble ${Math.round(bubble.top)}..${Math.round(bubble.bottom)}` };
    }
    """;

  private static async Task AssertClearOfThePlayAsync(IPage page, string title, string viewport)
  {
    // Where things come to rest: the bubble and the cards slide in.
    await page.EvaluateAsync("() => Promise.all(document.getAnimations().filter(a => a.effect?.getComputedTiming().iterations !== Infinity).map(a => a.finished.catch(() => null)))");
    var found = await page.EvaluateAsync<System.Text.Json.JsonElement>(BubbleOverlaps);
    var where = found.GetProperty("where").GetString();
    found.GetProperty("inView").GetBoolean().Should().BeTrue($"the {title} step is on screen at {viewport} ({where})");
    found.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should()
      .BeEmpty($"the {title} step covers nothing of the felt, the status line, the hand or the buttons at {viewport} ({where})");
    found.GetProperty("tappable").EnumerateArray().Select(e => e.GetString()).Should()
      .BeEquivalentTo(found.GetProperty("buttons").EnumerateArray().Select(e => e.GetString()), $"the step's buttons can be tapped at {viewport}");
  }

  /// <summary>A coach step is up, or it is the learner's move.</summary>
  private const string NextMoment = """
    () => !!document.querySelector('[data-testid=coach-tip], [data-testid=next-hand]:not([disabled])')
      || !!document.querySelector('[data-testid=deal]:not([disabled])')
      || /^(YOUR BID|NAME TRUMP|PICK A CARD TO PLAY|GIVE A CARD TO)/.test(document.querySelector('[data-testid=status]')?.textContent.trim() ?? '')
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

  private static string Slug(string title) =>
    Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
}
