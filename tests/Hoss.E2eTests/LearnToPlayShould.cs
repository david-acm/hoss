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
  [InlineData("mobile", "neon")]
  [InlineData("medium")]
  [InlineData("large")]
  [InlineData("se-safari")]
  public async Task CoachTheLessonHandOneIdeaAtATimeUntilTheScore(string screen, string? theme = null)
  {
    var viewport = theme is null ? screen : $"{screen}-{theme}";
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    using var hint = app.WithFeature(HossFeatures.BidHint);
    var (_, width, height) = Screens.Viewports.Concat(Screens.Phones).Single(v => v.Name == screen);
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
    });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
    await page.AddInitScriptAsync(TitleLog);
    if (theme is not null)
      await page.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");

    await page.ClickAsync("[data-testid=learn-to-play]");
    await Assertions.Expect(page).ToHaveURLAsync(Lesson, new() { Timeout = 15_000 });

    var taught = new List<string>();
    var trace = new List<string>();
    for (var look = 0; !taught.Contains("SCORING"); look++)
    {
      trace.Add(await page.EvaluateAsync<string>(Moment));
      Directory.CreateDirectory(Screens.Directory);
      await File.WriteAllLinesAsync(Path.Join(Screens.Directory, $"61-learn-trace-{viewport}.txt"), trace);
      look.Should().BeLessThan(80, $"the lesson reaches the score (taught so far: {string.Join(", ", taught)})");
      await Assertions.Expect(page.Locator("[data-testid=coach-skip]")).ToBeVisibleAsync();   // SKIP is always there

      if (await StepAsync(page) is { } step)
      {
        if (!taught.Contains(step.Title))
        {
          taught.Add(step.Title);
          await SaveAsync(page, $"61-learn-{taught.Count:00}-{Slug(step.Title)}", viewport, width, height);
          await AssertClearOfThePlayAsync(page, step.Title, viewport);
        }
        if (step.Title != "SCORING")
          await AnswerAsync(page, step.Tip);
        continue;
      }

      await MakeMyMoveAsync(page);
    }

    taught.Should().StartWith(["YOUR TABLE", "DEAL"]).And.Contain("THE OTHER SUITS").And.EndWith("SCORING");
    // The bots choose by the game's random code (SeededDeck), so the bidding differs from one lesson to the next; but the
    // learner is always asked, a Hoss before their turn included (docs/rules.md, decision 5).
    taught.Should().Contain("YOUR BID");
    taught.Should().Contain(t => t.StartsWith("TRUMP IS ", StringComparison.Ordinal), "the trump ladder's first part");
    taught.IndexOf("THE OTHER SUITS").Should().Be(taught.FindIndex(t => t.StartsWith("TRUMP IS ", StringComparison.Ordinal)) + 1, "NEXT leads from the trump ladder to the other suits");
    await Assertions.Expect(page.Locator("[data-testid=coach-text]")).ToContainTextAsync("Only the bidders score");

    await page.ClickAsync("[data-testid=coach-ok]");   // PLAY ON

    await Assertions.Expect(page.Locator("[data-testid=coach]")).ToHaveCountAsync(0);
    await Assertions.Expect(page).ToHaveURLAsync(new Regex(@"/games/\d+/play\?playerId=\d+$"));
  }

  [Theory]   // TEMPORARY: eight times, to meet the learner naming trump
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  [InlineData(4)]
  [InlineData(5)]
  [InlineData(6)]
  [InlineData(7)]
  [InlineData(8)]
  public async Task ShowTheTrumpLadderInTwoSteps(int time)
  {
    Console.WriteLine($"MISSED-TAP-TIME {time}");
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    // A clip of the ladder's two parts for the PR (test-results/screenshots/videos).
    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = 390, Height = 844 },
      RecordVideoDir = Path.Join(Screens.Directory, "videos"),
      RecordVideoSize = new() { Width = 390, Height = 844 },
    });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=learn-to-play]");
    await Assertions.Expect(page).ToHaveURLAsync(Lesson, new() { Timeout = 15_000 });

    await ReachTheTrumpLadderAsync(page);

    // The ladder's two parts (the WebTests prove the bots wait meanwhile: LessonHoldShould).
    await Assertions.Expect(page.Locator("[data-testid=coach-ladder][data-part=Trump]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=ladder-bar]")).ToHaveTextAsync(["RIGHT BAR", "LEFT BAR"]);
    await SettledAsync(page);
    await SaveAsync(page, "62-learn-ladder-trump", "mobile", 390, 844);

    await page.Locator("[data-testid=coach-tip][data-tip=Ladder] [data-testid=coach-ok]").ClickAsync();   // NEXT
    await Assertions.Expect(page.Locator("[data-testid=coach-ladder][data-part=OtherSuits]")).ToBeVisibleAsync();
    await Assertions.Expect(page.Locator("[data-testid=ladder-missing]")).ToHaveCountAsync(1);
    await SettledAsync(page);
    await SaveAsync(page, "62-learn-ladder-other-suits", "mobile", 390, 844);
    await page.Locator("[data-testid=coach-tip][data-tip=OtherSuits] [data-testid=coach-ok]").ClickAsync();   // GOT IT
    await Assertions.Expect(page.Locator("[data-testid=coach-ladder]")).ToHaveCountAsync(0);
  }

  /// <summary>
  /// Your trumps glow, without end, as the coach shows the trump ladder (#498): a card can be dragged all the same, one that
  /// glows and one that doesn't, and a short drag let go over its own card is no tap. The deal is always the
  /// same (<see cref="SeededDeck"/>) and gives the learner no club, so nothing glows in the one lesson in ten where a bot names
  /// clubs: another lesson is taken then, where the bots choose again.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task LetTheCardsBeArrangedWhileTheCoachMakesThemGlow(string theme)
  {
    using var learn = app.WithFeature(HossFeatures.LearnMode);
    for (var lesson = 1; !await ArrangedWhileGlowingAsync(theme); lesson++)
      lesson.Should().BeLessThan(6, "in most lessons the learner holds a trump");
  }

  /// <summary>One lesson of <see cref="LetTheCardsBeArrangedWhileTheCoachMakesThemGlow"/>: false when the learner holds no trump.</summary>
  private async Task<bool> ArrangedWhileGlowingAsync(string theme)
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = 1280, Height = 800 } });
    var page = await context.NewPageAsync();
    page.Dialog += async (_, dialog) => await dialog.AcceptAsync();
    await page.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    await page.GotoAsync("/");
    await page.Locator("input[placeholder='Your name']").FillAsync("Alice");
    await page.ClickAsync("[data-testid=learn-to-play]");
    await Assertions.Expect(page).ToHaveURLAsync(Lesson, new() { Timeout = 15_000 });

    // The bots wait while the ladder is up, so the hand stays as it is.
    await ReachTheTrumpLadderAsync(page);
    await SettledAsync(page);
    var glowing = page.Locator("[data-testid=hand] > [data-coach=focus]");
    if (await glowing.CountAsync() == 0)
    {
      await Assertions.Expect(page.Locator("[data-testid=hand] > [data-trump=true]")).ToHaveCountAsync(0);   // no trump, so rightly no glow
      return false;
    }
    (await glowing.First.EvaluateAsync<int>("card => card.getAnimations().length")).Should().Be(1, "it glows");

    var cards = page.Locator("[data-testid=hand] > [data-testid^=card-]");
    async Task<string[]> OrderAsync() => await cards.EvaluateAllAsync<string[]>("all => all.map(card => card.dataset.testid)");
    async Task DragAsync(string card, int by)
    {
      var box = (await page.Locator($"[data-testid=hand] > [data-testid={card}]").BoundingBoxAsync())!;
      var (x, y) = (box.X + box.Width / 2, box.Y + box.Height / 2);
      await page.Mouse.MoveAsync(x, y);
      await page.Mouse.DownAsync();
      await page.Mouse.MoveAsync(x + by, y, new() { Steps = 8 });
      await Assertions.Expect(page.Locator("[data-testid=hand] [data-lifted]")).ToHaveAttributeAsync("data-testid", card);
      await page.Mouse.UpAsync();
      await Assertions.Expect(page.Locator("[data-testid=hand][data-dragging]")).ToHaveCountAsync(0);
    }

    // To the far right, twice: the first card, then the one now first.
    for (var i = 0; i < 2; i++)
    {
      var before = await OrderAsync();
      await DragAsync(before[0], 1000);
      (await OrderAsync()).Should().Equal([.. before[1..], before[0]]);
    }
    var order = await OrderAsync();
    await DragAsync(order[2], 12);
    (await OrderAsync()).Should().Equal(order);
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-state=selected]")).ToHaveCountAsync(0);
    await Assertions.Expect(glowing.First).ToBeVisibleAsync();
    return true;
  }

  /// <summary>Plays the lesson until the trump ladder's first part is up, and leaves it up.</summary>
  private static async Task ReachTheTrumpLadderAsync(IPage page)
  {
    for (var look = 0; !await page.Locator("[data-testid=coach-ladder]").IsVisibleAsync(); look++)
    {
      look.Should().BeLessThan(80, "the lesson reaches the trump ladder");
      if (await StepAsync(page) is not { } step)
        await MakeMyMoveAsync(page);
      else if (step.Tip != "Ladder")   // it can come up between the two looks: answered, it would be gone
        await AnswerAsync(page, step.Tip);
    }
  }

  /// <summary>Every finite animation on the page has finished (the ladder's cards have landed).</summary>
  private static Task SettledAsync(IPage page) =>
    page.EvaluateAsync("() => Promise.all(document.getAnimations().filter(a => a.effect?.getComputedTiming().iterations !== Infinity).map(a => a.finished.catch(() => null)))");

  /// <summary>The coach's step on screen, its id and title read together (a step can change between two reads).</summary>
  private static async Task<(string Tip, string Title)?> StepAsync(IPage page)
  {
    var step = await page.EvaluateAsync<string?>("() => { const t = document.querySelector('[data-testid=coach-tip]'); return t ? t.dataset.tip + '|' + t.querySelector('[data-testid=coach-title]').textContent.trim() : null; }");
    return step is null ? null : (step[..step.IndexOf('|')], step[(step.IndexOf('|') + 1)..]);
  }

  /// <summary>Answers step <paramref name="tip"/> only (GOT IT / NEXT, or the move it lights up), then waits for it to go.</summary>
  private static async Task AnswerAsync(IPage page, string tip)
  {
    var here = $"[data-testid=coach-tip][data-tip={tip}]";
    try
    {
      if (await page.Locator($"{here} [data-testid=coach-ok]").IsVisibleAsync())
        await page.Locator($"{here} [data-testid=coach-ok]").ClickAsync(new() { Timeout = 2_000 });
      else if (await page.Locator(here).IsVisibleAsync())
        await FollowTheSuggestionAsync(page);
    }
    catch (TimeoutException)
    {
      // The step went by meanwhile: look again.
    }
    await WaitForAsync(page, $"() => !document.querySelector('{here}')");
  }

  /// <summary>An action step lights up one move: make it (a suit is then confirmed, a card then played).</summary>
  private static async Task FollowTheSuggestionAsync(IPage page)
  {
    try
    {
      var focus = page.Locator("[data-coach=focus]").First;
      var id = await focus.GetAttributeAsync("data-testid", new() { Timeout = 2_000 }) ?? "";
      Console.WriteLine($"MISSED-TAP-GOING {id}");
      await focus.ClickAsync(new() { Timeout = 2_000 });
      Console.WriteLine($"MISSED-TAP-TAPPED {id}");
      if (id.StartsWith("trump-suit-", StringComparison.Ordinal))
        await page.Locator("[data-testid=confirm-trump]").ClickAsync(new() { Timeout = 2_000 });
      else if (id.StartsWith("card-", StringComparison.Ordinal))
        await page.Locator("[data-testid=play]").ClickAsync(new() { Timeout = 2_000 });
    }
    catch (TimeoutException e)
    {
      Console.WriteLine($"MISSED-TAP {e.Message}\nMISSED-TAP-PAGE {await page.EvaluateAsync<string>("() => JSON.stringify([...document.querySelectorAll('[data-coach=focus],[data-testid^=trump-suit-],[data-testid=confirm-trump],[data-testid^=bid-],.scene,.actions')].map(e => [e.className, e.dataset.testid, e.dataset.coach, e.dataset.enter, e.disabled, getComputedStyle(e).visibility, e.getAttribute('style')]))")}");   // TEMPORARY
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
      const tip = document.querySelector('[data-testid=coach-tip]');
      if (!tip) return null;   // the step went by meanwhile (an action step answered by the table)
      const bubble = tip.getBoundingClientRect();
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
    var found = await page.EvaluateAsync<System.Text.Json.JsonElement?>(BubbleOverlaps);
    if (found is not { ValueKind: System.Text.Json.JsonValueKind.Object } at)
      return;
    found = at;
    var where = found.Value.GetProperty("where").GetString();
    found.Value.GetProperty("inView").GetBoolean().Should().BeTrue($"the {title} step is on screen at {viewport} ({where})");
    found.Value.GetProperty("covered").EnumerateArray().Select(e => e.GetString()).Should()
      .BeEmpty($"the {title} step covers nothing of the felt, the status line, the hand or the buttons at {viewport} ({where})");
    found.Value.GetProperty("tappable").EnumerateArray().Select(e => e.GetString()).Should()
      .BeEquivalentTo(found.Value.GetProperty("buttons").EnumerateArray().Select(e => e.GetString()), $"the step's buttons can be tapped at {viewport}");
  }

  /// <summary>Every coach title the page shows, in order, with the time (for the trace).</summary>
  private const string TitleLog = """
    window.__coach = [];
    new MutationObserver(() => {
      const t = document.querySelector('[data-testid=coach-title]')?.textContent.trim() ?? '-';
      if (window.__coach[window.__coach.length - 1]?.t !== t)
        window.__coach.push({ t, at: new Date().toISOString().slice(11, 23) });
    }).observe(document, { subtree: true, childList: true, characterData: true });
    document.addEventListener('click', e => window.__coach.push({ t: 'click ' + (e.target.closest('[data-testid]')?.dataset.testid ?? e.target.tagName), at: new Date().toISOString().slice(11, 23) }), true);
    """;

  /// <summary>What the page shows now, one line: the coach's step, the status, the stage and the summary.</summary>
  private const string Moment = """
    () => [new Date().toISOString().slice(11, 19), document.querySelector('[data-testid=game]')?.dataset.stage,
      'summary=' + (document.querySelector('[data-testid=game]')?.dataset.summary ?? '-'),
      'coach=' + (document.querySelector('[data-testid=coach-title]')?.textContent.trim() ?? (document.querySelector('[data-testid=coach-lesson]') ? 'LESSON' : '-')),
      'status=' + (document.querySelector('[data-testid=status]')?.textContent.trim() ?? ''),
      'titles=' + (window.__coach ?? []).map(c => c.at + ' ' + c.t).join(', ')].join(' | ')
    """;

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
      Path = Path.Join(Screens.Directory, $"{step}-{viewport}.png"),
      FullPage = true,
      Animations = ScreenshotAnimations.Disabled,
    });
    BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)).Should().Be(height, $"{step} must not scroll vertically at {viewport}");
    BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)).Should().Be(width, $"{step} must not scroll horizontally at {viewport}");
  }

  private static string Slug(string title) =>
    Regex.Replace(title.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
}
