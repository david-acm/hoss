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
          await SaveAsync(page, $"61-learn-{taught.Count}-{Slug(title)}", viewport, width, height);
          await AssertClearOfThePlayAsync(page, title, viewport);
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
      if (await page.Locator("[data-testid=next-hand]:not([disabled])").IsVisibleAsync())
      {
        await page.Locator("[data-testid=next-hand]").ClickAsync(new() { Timeout = 2_000 });   // the hand summary: CONTINUE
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
  /// Where the bubble sits (owner, 2026-12-15): over the felt's middle-top, below the partner's badge and their bid or
  /// card, so the partner stays in view, and clear of the rest of the trick and of the status line; its buttons tappable.
  /// Answers what it covers, and whether each button is the topmost thing at its centre.
  /// </summary>
  private const string BubbleOverlaps = """
    () => {
      const bubble = document.querySelector('[data-testid=coach-tip]').getBoundingClientRect();
      const felt = document.querySelector('[data-testid=table]').getBoundingClientRect();
      const hits = r => r.width > 1 && r.height > 1 && r.left < bubble.right - .5 && r.right > bubble.left + .5
        && r.top < bubble.bottom - .5 && r.bottom > bubble.top + .5;
      const name = e => e.dataset.testid ?? e.closest('[data-place]')?.dataset.place ?? e.className;
      const shown = e => {
        for (let a = e; a && a !== document.body; a = a.parentElement) {
          const style = getComputedStyle(a);
          if (style.display === 'none' || style.visibility === 'hidden' || parseFloat(style.opacity) < .05) return false;
        }
        return true;
      };
      // The partner (badge, and their bid or card), every card of the trick, and the status line. The opponents' and
      // your own bids may sit under it while you read: they are the bids, not the trick.
      const covered = [];
      for (const e of document.querySelectorAll('[data-testid=table-seat-top] [data-testid^=seat-badge], [data-testid=status], '
          + '.felt [data-place] .playing-card, .felt [data-place=top] .bid-card, .felt [data-place=top] [data-testid=bid-next]'))
        if (shown(e) && hits(e.getBoundingClientRect())) covered.push(name(e) + ' ' + (e.textContent ?? '').trim().slice(0, 20));
      const tappable = ['coach-ok', 'coach-skip'].filter(id => {
        const r = document.querySelector(`[data-testid=${id}]`).getBoundingClientRect();
        const top = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        return top && top.closest(`[data-testid=${id}]`);
      });
      const inside = bubble.left >= felt.left - .5 && bubble.right <= felt.right + .5 && bubble.top >= felt.top - .5 && bubble.bottom <= felt.bottom + .5;
      return { covered, tappable, inside,
        where: `bubble ${Math.round(bubble.top)}..${Math.round(bubble.bottom)}, felt ${Math.round(felt.top)}..${Math.round(felt.bottom)}` };
    }
    """;

  private static async Task AssertClearOfThePlayAsync(IPage page, string title, string viewport)
  {
    // Where things come to rest: the bubble and the cards slide in.
    await page.EvaluateAsync("() => Promise.all(document.getAnimations().filter(a => a.effect?.getComputedTiming().iterations !== Infinity).map(a => a.finished.catch(() => null)))");
    var found = await page.EvaluateAsync<System.Text.Json.JsonElement>(BubbleOverlaps);
    var where = found.GetProperty("where").GetString();
    found.GetProperty("inside").GetBoolean().Should().BeTrue($"the {title} bubble sits on the felt at {viewport} ({where})");
    found.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should()
      .BeEmpty($"the {title} bubble leaves the partner, the trick and the status line in view at {viewport} ({where})");
    found.GetProperty("tappable").EnumerateArray().Select(e => e.GetString()).Should()
      .BeEquivalentTo(["coach-ok", "coach-skip"], $"GOT IT and SKIP can be tapped at {viewport}");
  }

  /// <summary>A coach bubble is up, or it is the learner's move.</summary>
  private const string NextMoment = """
    () => !!document.querySelector('[data-testid=coach-tip], [data-testid=next-hand]:not([disabled])')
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
