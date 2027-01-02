using Hoss.Features.GetFeatures;

namespace Hoss.E2eTests;

/// <summary>
/// The first game (the TapAndSee flag, docs/first-game.md) in a real browser: a new player lands on a card to play, and after
/// the name on the mission path; each mission plays through by its one glowing control, on small phones, an iPad both ways and in
/// Spanish, with the wooden table and with neon. At every step
/// nothing scrolls, the control is whole on screen and on top, the words cover nothing and keep their box's size, the rings and
/// the arrows are on what the words are about, and the finger is on the control. The missions run side by side (<c>/learn?mission=N</c>).
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class FirstGameInABrowserShould(HossAppFixture app)
{
  private const string Tap = "button[data-coach=focus]:not([disabled])";

  private static readonly (string Name, int Width, int Height)[] Sizes =
  [
    ("se-safari", 375, 553), ("mobile", 390, 844), ("fold", 344, 882), ("ipad", 820, 1180), ("ipad-sideways", 1180, 820),
    ("ipad-mini-safari", 744, 1059), ("ipad-short", 820, 992), ("ipad-9-sideways", 1024, 768),
  ];

  private async Task<IPage> OpenAsync(IBrowserContext context, string path, string? name = "Ann", string? theme = null, string? lesson = null)
  {
    await SmokeDevice.HoldAsync(context);
    if (theme is not null)
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    if (lesson is not null)
      await context.AddInitScriptAsync($"localStorage.getItem('hoss-lesson') ?? localStorage.setItem('hoss-lesson', '{lesson}');");
    if (name is not null)
      await context.AddInitScriptAsync($"localStorage.setItem('hoss-name', '{name}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync(path);
    return page;
  }

  private Task<IBrowserContext> ContextAsync(int width, int height, string? locale = null, ReducedMotion motion = ReducedMotion.NoPreference) =>
    app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true, Locale = locale, ReducedMotion = motion });

  [Fact]
  public async Task StartANewPlayerOnACardAndAskTheNameAfterTheWin()
  {
    using var flag = app.WithFlags(HossFeatures.TapAndSee);
    await Task.WhenAll(Sizes.Select(async size =>
    {
      await using var context = await ContextAsync(size.Width, size.Height);
      var page = await OpenAsync(context, "/", name: null);

      await Assertions.Expect(page).ToHaveURLAsync($"{app.BaseUrl.TrimEnd('/')}/learn", new() { Timeout = 15_000 });
      await SaveAndCheckAsync(page, "70-first-game-0-queen", size.Name);
      await page.Locator(Tap).Last.ClickAsync();   // the king: either card beats the queen
      await page.Locator("[data-testid=learn-go-on]").WaitForAsync(new() { Timeout = 15_000 });
      await SaveAndCheckAsync(page, "70-first-game-1-won", size.Name);
      await page.Locator("[data-testid=learn-go-on]").ClickAsync();
      await page.Locator("[data-testid=learn-name]").WaitForAsync(new() { Timeout = 15_000 });
      await page.Locator("[data-testid=learn-name-field]").FillAsync("Ann");
      await Assertions.Expect(page.Locator("[data-testid=learn-name-done]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await SaveAsync(page, "70-first-game-2-name", size.Name);
      await page.Locator("[data-testid=learn-name-done]").ClickAsync();
      await page.Locator("[data-testid=mission-path] svg [data-marker]").WaitForAsync(new() { State = WaitForSelectorState.Attached });
      await SaveAndCheckAsync(page, "70-first-game-3-path", size.Name);

      // Someone who closes the page there comes back to it, and may leave it for the landing page, which says how far they are.
      await page.GotoAsync("/");
      await page.Locator("[data-testid=mission-path]").WaitForAsync(new() { Timeout = 15_000 });
      await page.Locator("[data-testid=leave-path]").ClickAsync();
      await Assertions.Expect(page.Locator("[data-testid=learn-to-play]")).ToContainTextAsync("0 of 5 missions done");
      await page.GotoAsync("/");
      await page.Locator("[data-testid=play-bots]").WaitForAsync();
      page.Url.Should().NotContain("/learn");
    }));
  }

  /// <summary>The way every deploy's smoke test takes on a site with the flag on.</summary>
  [Fact]
  public async Task LetSomeoneWhoKnowsHowThroughToTheLandingPage()
  {
    using var flag = app.WithFlags(HossFeatures.TapAndSee);
    await using var context = await ContextAsync(390, 844);
    var page = await OpenAsync(context, "/", name: null);

    await page.ReachTheLandingAsync();

    await Assertions.Expect(page.Locator("[data-testid=learn-to-play]")).ToBeVisibleAsync();
  }

  /// <summary>Every mission on one screen, and the one with the most kinds of step on another.</summary>
  [Theory]
  [InlineData("se-safari", null, null, "fold", null)]
  [InlineData("mobile", "es", "neon", "ipad-sideways", null)]
  [InlineData("ipad", null, "neon", "fold", "es")]
  [InlineData("ipad-short", "es", null, "ipad-mini-safari", null)]
  [InlineData("ipad-9-sideways", null, null, "ipad-sideways", "es")]
  public async Task PlayEveryMissionByItsOneGlowingControl(string screen, string? language, string? theme, string another, string? itsLanguage)
  {
    using var flags = app.WithFlags(HossFeatures.TapAndSee, HossFeatures.Spanish);
    await Task.WhenAll(Enumerable.Range(1, 5).Select(mission => PlayTheMissionAsync(mission, Sizes.Single(s => s.Name == screen), language, theme))
      .Append(PlayTheMissionAsync(3, Sizes.Single(s => s.Name == another), itsLanguage, theme: null)));
  }

  /// <summary>Someone who wins the first trick with the king sees the king in the first reward, in either look and language.</summary>
  [Theory]
  [InlineData(null, null)]
  [InlineData("es", "neon")]
  public async Task RewardTheKingWhereTheKingWon(string? language, string? theme)
  {
    using var flags = app.WithFlags(HossFeatures.TapAndSee, HossFeatures.Spanish);
    await using var context = await ContextAsync(390, 844, language);
    var page = await OpenAsync(context, "/learn", theme: theme);
    var king = page.Locator("[data-testid=hand] [data-testid=card-KD]:not([disabled])");
    await king.ClickAsync(new() { Timeout = 30_000 });
    await page.Locator("[data-testid=learn-go-on]").ClickAsync(new() { Timeout = 30_000 });
    await page.Locator("[data-testid=mission-1]").ClickAsync(new() { Timeout = 30_000 });
    for (var taps = 1; !await page.Locator("[data-testid=learn-reward]").IsVisibleAsync(); taps++)
    {
      taps.Should().BeLessThan(15, "a mission is a few taps, NEXT's among them");
      await page.Locator(Tap).First.WaitForAsync(new() { Timeout = 60_000 });
      if (await page.Locator("[data-testid=learn-reward]").IsVisibleAsync())
        break;
      var step = await page.Locator("[data-testid=learn]").GetAttributeAsync("data-step");
      await page.Locator(Tap).Last.ClickAsync();
      await page.WaitForFunctionAsync("step => document.querySelector('[data-testid=learn]')?.dataset.step !== step", step);
    }

    await page.Locator("[data-testid=learn-reward] .picture text").First.WaitForAsync(new() { Timeout = 30_000 });
    (await page.Locator("[data-testid=learn-reward] .picture text").AllTextContentsAsync()).Should().Equal("10", "Q", "9", "K");
    await page.Locator("[data-testid=learn-continue]").WaitForAsync(new() { Timeout = 30_000 });
    await SaveAndCheckAsync(page, "71-mission1-reward-king", string.Join('-', new[] { language ?? "en", theme ?? "wood" }));
  }

  private async Task PlayTheMissionAsync(int mission, (string Name, int Width, int Height) size, string? language, string? theme)
  {
    await using var context = await ContextAsync(size.Width, size.Height, language);
    var page = await OpenAsync(context, $"/learn?mission={mission}", theme: theme);
    var what = string.Join('-', new[] { size.Name, language, theme }.OfType<string>());
    for (var taps = 1; ; taps++)
    {
      taps.Should().BeLessThan(15, "a mission is a few taps, NEXT's among them");
      await page.Locator(Tap).First.WaitForAsync(new() { Timeout = 60_000 });
      if (await page.Locator("[data-testid=learn-reward]").IsVisibleAsync())
      {
        await page.WaitForTimeoutAsync(2_600);   // the picture has come together
        await SaveAndCheckAsync(page, $"71-mission{mission}-reward", what);
        return;
      }
      await SaveAndCheckAsync(page, $"71-mission{mission}-{taps:00}", what);
      var step = await page.Locator("[data-testid=learn]").GetAttributeAsync("data-step");
      await page.Locator(Tap).Last.ClickAsync();   // where the learner chooses: HOSS, and the weaker card
      await page.WaitForFunctionAsync("step => document.querySelector('[data-testid=learn]')?.dataset.step !== step", step);
    }
  }

  /// <summary>
  /// With a game waiting the landing page is at its longest, and KEEP LEARNING is its last line: on a tablet the page's links never lie over
  /// it, and it opens the lesson at once, since that takes nobody's seat.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepTheWayIntoTheLessonClearOfThePagesLinks(string theme)
  {
    using var flags = app.WithFlags(HossFeatures.TapAndSee, HossFeatures.Spanish, HossFeatures.Records);
    using var api = app.Api();
    var (code, viewer) = await DesktopShould.IntoTheSecondTrickAsync(api);
    await Task.WhenAll(Sizes.Select(async size =>
    {
      await using var context = await ContextAsync(size.Width, size.Height, "es");
      await SeatBook.RememberIn(context, $"/games/{code}/play?playerId={viewer}");
      var page = await OpenAsync(context, "/", theme: theme, lesson: """{"done":["trick","trump"]}""");
      await page.Locator("[data-testid=resume-strip]").WaitForAsync(new() { Timeout = 30_000 });
      var link = page.Locator("[data-testid=learn-to-play]");
      await link.ScrollIntoViewIfNeededAsync();
      await SettledAsync(page);
      await SaveAsync(page, "76-landing-keep-learning", $"{size.Name}-{theme}");
      (await link.EvaluateAsync<string[]>("""
        link => {
          const r = link.getBoundingClientRect(), found = [];
          for (const x of [.02, .25, .5, .75, .98]) {
            const top = document.elementFromPoint(r.left + r.width * x, r.top + r.height / 2);
            if (!link.contains(top)) found.push(`at ${Math.round(r.left + r.width * x)},${Math.round(r.top)}: ${top ? `<${top.localName}> "${top.textContent.trim().slice(0, 40)}"` : 'off the screen'}`);
          }
          const foot = document.querySelector('.foot').getBoundingClientRect();
          if (foot.left < -1 || foot.right > innerWidth + 1) found.push(`the links leave the screen: ${foot.left} to ${foot.right}`);
          return found;
        }
        """)).Should().BeEmpty($"the way into the lesson can be tapped at {size.Name}");
      await link.ClickAsync();
      await page.Locator("[data-testid=mission-path]").WaitForAsync(new() { Timeout = 30_000 });
    }));
  }

  /// <summary>The path in both looks: two missions done, the end of it, the way to a real game; and the marker that walks on after a reward.</summary>
  [Theory]
  [InlineData("wood", "en")]
  [InlineData("neon", "es")]
  public async Task ShowHowFarTheLearnerIs(string theme, string language)
  {
    using var flags = app.WithFlags(HossFeatures.TapAndSee, HossFeatures.Spanish);
    await Task.WhenAll(Sizes.Select(async size =>
    {
      var what = $"{size.Name}-{language}-{theme}";
      await using (var context = await ContextAsync(size.Width, size.Height, language))
      {
        var page = await OpenAsync(context, "/learn", theme: theme, lesson: """{"done":["trick","trump"]}""");
        await page.Locator("[data-testid=mission-path] svg [data-marker]").WaitForAsync(new() { State = WaitForSelectorState.Attached, Timeout = 15_000 });
        await SaveAndCheckAsync(page, "75-path-two-done", what);
        (await page.Locator("[data-testid=mission-path] button:disabled").CountAsync()).Should().Be(3, "two missions and the real game");
      }
      await using (var context = await ContextAsync(size.Width, size.Height, language, size.Name == "fold" ? ReducedMotion.Reduce : ReducedMotion.NoPreference))
      {
        var page = await OpenAsync(context, "/learn", theme: theme, lesson: """{"done":["trick"]}""");
        await page.Locator("[data-testid=mission-path] svg [data-marker]").WaitForAsync(new() { State = WaitForSelectorState.Attached, Timeout = 15_000 });
        await SaveAndCheckAsync(page, "75-path-one-done", what);   // on the road's other side
      }
      await using (var context = await ContextAsync(size.Width, size.Height, language))
      {
        var page = await OpenAsync(context, "/learn", theme: theme, lesson: """{"done":["trick","trump","bid","set","hoss"]}""");
        await page.Locator("[data-testid=mission-path] svg [data-marker]").WaitForAsync(new() { State = WaitForSelectorState.Attached, Timeout = 15_000 });
        await SettledAsync(page);
        await SaveAsync(page, "75-path-all-done", what);
        await page.Locator("[data-testid=a-real-game]").ClickAsync();
        await SaveAndCheckAsync(page, "75-path-end", what);
      }
    }));
  }

  [Fact]
  public async Task WalkOnAfterTheLastMissionToTheRealGame()
  {
    using var flag = app.WithFlags(HossFeatures.TapAndSee);
    await using var context = await ContextAsync(390, 844);
    var page = await OpenAsync(context, "/learn", lesson: """{"done":["trick","trump","bid","set"]}""");
    await page.Locator("[data-testid=mission-5]").ClickAsync();
    while (!await page.Locator("[data-testid=learn-continue]").IsVisibleAsync())
    {
      await page.Locator(Tap).First.WaitForAsync(new() { Timeout = 60_000 });
      if (await page.Locator("[data-testid=learn-continue]").IsVisibleAsync())
        break;
      var step = await page.Locator("[data-testid=learn]").GetAttributeAsync("data-step");
      await page.Locator(Tap).First.ClickAsync();
      await page.WaitForFunctionAsync("step => document.querySelector('[data-testid=learn]')?.dataset.step !== step", step);
    }
    await page.Locator("[data-testid=learn-continue]").ClickAsync();

    await page.Locator("[data-testid=learn-end]").WaitForAsync(new() { Timeout = 15_000 });
    await Assertions.Expect(page.Locator("[data-testid=play-a-real-one]")).ToBeEnabledAsync();
    await page.ReloadAsync();
    await Assertions.Expect(page.Locator("[data-testid=missions-done]")).ToHaveTextAsync("All five missions done");
  }

  /// <summary>BACK from the weaker card's loss to the choice, then the other card; and from there to where the lesson was opened.</summary>
  [Fact]
  public async Task GoBackToAChoiceAndThenToTheStart()
  {
    using var flag = app.WithFlags(HossFeatures.TapAndSee);
    await using var context = await ContextAsync(390, 844);
    var page = await OpenAsync(context, "/learn?mission=4");
    var learn = page.Locator("[data-testid=learn]");
    var back = page.Locator("[data-testid=learn-back]");
    async Task<string> TapAsync(ILocator control)
    {
      var step = await learn.GetAttributeAsync("data-step");
      await control.ClickAsync();
      await page.WaitForFunctionAsync("step => document.querySelector('[data-testid=learn]')?.dataset.step !== step", step);
      await page.Locator(Tap).First.WaitForAsync(new() { Timeout = 60_000 });
      return (await learn.GetAttributeAsync("data-step"))!;
    }

    await page.Locator(Tap).First.WaitForAsync(new() { Timeout = 60_000 });
    await Assertions.Expect(back).ToHaveCountAsync(0);
    var stops = new Stack<string>([(await learn.GetAttributeAsync("data-step"))!]);
    while (await page.Locator(Tap).CountAsync() == 1)
      stops.Push(await TapAsync(page.Locator(Tap)));
    var choice = stops.Pop();

    await TapAsync(page.Locator(Tap).Last);   // the queen, which loses
    await TapAsync(page.Locator("[data-testid=learn-take-back]"));
    (await TapAsync(back)).Should().Be(choice);
    await Assertions.Expect(page.Locator(Tap)).ToHaveCountAsync(2);
    await SaveAndCheckAsync(page, "74-first-game-back-at-the-choice", "mobile");

    while (stops.TryPop(out var before))
    {
      await page.WaitForTimeoutAsync(700);   // sooner is a double tap
      (await TapAsync(back)).Should().Be(before);
      await SaveAndCheckAsync(page, $"74-first-game-back-{stops.Count:00}", "mobile");
    }
    await Assertions.Expect(back).ToHaveCountAsync(0);
  }

  /// <summary>NEXT until the timeline is at <paramref name="frame"/>: its words wait, its marbles don't.</summary>
  private static async Task GoOnToFrameAsync(IPage page, int frame)
  {
    var timeline = page.Locator("[data-testid=game-timeline]");
    while (true)
    {
      await page.Locator("[data-testid=timeline-next]:not([disabled]), [data-testid=timeline-done]:not([disabled])").WaitForAsync(new() { Timeout = 60_000 });
      var at = await timeline.GetAttributeAsync("data-frame");
      if (int.Parse(at!, System.Globalization.CultureInfo.InvariantCulture) >= frame)
        return;
      await page.Locator("[data-testid=timeline-next]").ClickAsync();
      await page.WaitForFunctionAsync("at => document.querySelector('[data-testid=game-timeline]')?.dataset.frame !== at", at);
    }
  }

  [Fact]
  public async Task StandStillWithReducedMotion()
  {
    using var flag = app.WithFlags(HossFeatures.TapAndSee);
    await using var context = await ContextAsync(390, 844, motion: ReducedMotion.Reduce);
    var page = await OpenAsync(context, "/how-to-play");
    await page.Locator("[data-testid=timeline-watch]").ClickAsync();
    for (var i = 0; i < 3; i++)
      await page.Locator("[data-testid=timeline-next]").ClickAsync();
    await SaveAsync(page.Locator("[data-testid=game-timeline]"), "72-timeline-still", "mobile");

    await page.GotoAsync("/learn?mission=4");
    await page.Locator(Tap).WaitForAsync(new() { Timeout = 60_000 });
    await page.Locator("[data-testid=learn-pointing] .arrows .head").First.WaitForAsync();
    (await page.Locator(Tap).EvaluateAsync<int>("tap => tap.getAnimations().length")).Should().Be(0, "the glow stands still");
    (await page.Locator(Tap).EvaluateAsync<string>("tap => getComputedStyle(tap).outlineStyle")).Should().Be("solid", "and is still there");
    (await page.Locator("[data-testid=learn-pointing]").EvaluateAsync<int>("p => p.getAnimations({ subtree: true }).length")).Should().Be(0, "the arrow is there at once");
  }

  [Fact]
  public async Task PlayTheWholeTimelineOnTheHowToPlayPage()
  {
    using var flag = app.WithFlags(HossFeatures.TapAndSee);
    await using var context = await ContextAsync(390, 844);
    var page = await OpenAsync(context, "/how-to-play");
    await page.Locator("[data-testid=timeline-watch]").ClickAsync();
    foreach (var (frame, name) in new[] { (8, "tricks"), (12, "broken"), (16, "quick-game-won") })
    {
      await GoOnToFrameAsync(page, frame);
      await SettledAsync(page);
      await SaveAsync(page.Locator("[data-testid=game-timeline]"), $"73-timeline-{name}", "mobile");
    }
  }

  /// <summary>What a step must be, as laid out once everything has landed.</summary>
  private const string Problems = """
    tap => {
      const found = [], box = e => e.getBoundingClientRect();
      const page = document.scrollingElement;
      if (page.scrollHeight > innerHeight + 1 || page.scrollWidth > innerWidth + 1) found.push(`the page scrolls: ${page.scrollWidth}x${page.scrollHeight}`);
      const taps = [...document.querySelectorAll(tap)], choosing = taps.length > 1;   // the learner picks one of them
      const [t] = taps;
      if (!t) return [...found, 'nothing to tap'];
      for (const t of taps) {
        const r = box(t);
        if (r.top < 0 || r.left < 0 || r.bottom > innerHeight + .5 || r.right > innerWidth + .5) found.push(`the control is off the screen: ${JSON.stringify(r)}`);
        const top = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        if (!top || !t.contains(top)) found.push(`the control is covered by ${top?.className}`);
        if (r.width < 36 || r.height < 44) found.push(`the control is small: ${Math.round(r.width)}x${Math.round(r.height)}`);
      }
      const back = document.querySelector('[data-testid=learn-back]');
      if (back) {
        const b = box(back), top = document.elementFromPoint(b.left + b.width / 2, b.top + b.height / 2);
        if (b.width < 36 || b.height < 44) found.push(`BACK is small: ${Math.round(b.width)}x${Math.round(b.height)}`);
        if (b.left < 0 || b.bottom > innerHeight + .5) found.push(`BACK is off the screen: ${JSON.stringify(b)}`);
        if (!top || !back.contains(top)) found.push(`BACK is covered by ${top?.className}`);
        for (const other of document.querySelectorAll('.coach > button, .lesson-words .big, [data-testid=hand] .playing-card, .scrim button:not([data-testid=learn-back]), .scrim .card-panel')) {
          const o = box(other);
          if (back.closest('.scrim') === other.closest('.scrim') && o.left < b.right - 1 && o.right > b.left + 1 && o.top < b.bottom - 1 && o.bottom > b.top + 1) found.push(`BACK lies on ${other.className}: "${other.textContent.trim()}"`);
        }
      }
      const panel = document.querySelector('.scrim .card-panel');
      for (const words of panel?.querySelectorAll('.kicker, .panel-line, .word, .means') ?? []) {
        const [w, p] = [box(words), box(panel)];
        if (w.bottom > p.bottom + 1 || w.right > p.right + 1 || w.left < p.left - 1) { found.push(`the card cuts its words: "${words.textContent.trim()}"`); break; }
      }
      if (panel && box(panel).top < 0) found.push(`the card starts ${Math.round(-box(panel).top)}px over the screen`);
      if (document.querySelector('.scrim')) return found;
      const parts = ['.top', '.felt', '.coach', '[data-testid=hand]', '.bid-pad, .actions .main'].map(s => [s, document.querySelector(s)]).filter(p => p[1]);
      for (let i = 0; i < parts.length; i++)
        for (let j = i + 1; j < parts.length; j++) {
          const [a, b] = [box(parts[i][1]), box(parts[j][1])];
          if (a.bottom > b.top + 1) found.push(`${parts[i][0]} runs ${Math.round(a.bottom - b.top)}px into ${parts[j][0]}`);
        }
      for (const words of document.querySelectorAll('.coach, .question')) {
        const w = box(words);
        for (const line of words.querySelectorAll('.lesson-words, .lesson-words *')) {
          const l = box(line);
          if (l.width > 0 && (l.top < w.top - 1 || l.bottom > w.bottom + 1 || l.left < w.left - 1 || l.right > w.right + 1)) { found.push(`the words leave their box: "${words.textContent.trim()}"`); break; }
        }
      }
      const coach = document.querySelector('.coach'), next = document.querySelector('.coach > button');
      if (coach) {
        const height = Math.round(box(coach).height);
        if (window.wordsBox && window.wordsBox !== height) found.push(`the words' box went from ${window.wordsBox}px to ${height}px: "${coach.textContent.trim()}"`);
        window.wordsBox = height;
      }
      const said = document.querySelector('[data-words] .lesson-words');
      if (next && said && box(said).bottom > box(next).top) found.push(`NEXT covers the words: "${said.textContent.trim()}"`);
      if (next) for (const card of document.querySelectorAll('[data-testid=hand] .playing-card'))
        if (box(card).top < box(next).bottom - 1) { found.push('NEXT covers a card in the hand'); break; }
      const [won, strip] = [document.querySelector('.question > button'), document.querySelector('.strip')];
      if (won && box(won).bottom > box(strip).top) found.push(`NEXT runs ${Math.round(box(won).bottom - box(strip).top)}px into the table`);
      if (won && said && box(said).bottom > box(won).top + 1) found.push('NEXT covers the first words');
      const [ladder, ada] = [document.querySelector('.felt .ladder'), document.querySelector('.seat-top .seat-badge')];
      if (ladder && box(ladder).top < box(ada).bottom - 1) found.push(`the cards from high to low cover ${Math.round(box(ada).bottom - box(ladder).top)}px of Ada's name`);
      const layer = document.querySelector('[data-testid=learn-pointing]');
      if (layer?.dataset.on) {
        const [, rings, arrows, finger] = layer.children, own = box(layer), k = own.width / layer.offsetWidth;
        const drawnAt = (clip, x, y) => !clip || document.createElement('canvas').getContext('2d').isPointInPath(new Path2D(/"(.*)"/.exec(clip)[1]), x, y, 'evenodd');
        for (const ring of rings.children) {
          const g = box(ring);
          for (const label of document.querySelectorAll('.felt .tag, .felt .seat-tag')) {
            const l = box(label), [x, y] = [(l.left + l.width / 2 - g.left) / k, (l.top + l.height / 2 - g.top) / k];
            const over = l.left < g.right + 6 && l.right > g.left - 6 && l.top < g.bottom + 6 && l.bottom > g.top - 6;
            if (over && l.width && drawnAt(ring.style.clipPath, x, y)) found.push(`the border lies over the label ${label.textContent.trim()}`);
          }
          if (ring.hidden || g.top < -1 || g.left < -1 || g.bottom > innerHeight + 1 || g.right > innerWidth + 1) found.push(`a ring is off the screen, or round nothing: ${layer.dataset.looks}`);
        }
        const looking = layer.dataset.on === 'look', shown = [...arrows.children].filter(a => !a.hasAttribute('hidden'));
        if (looking) for (const look of layer.dataset.looks.split('|'))
          for (const tag of document.querySelectorAll(`${look} .tag, ${look} ~ .seat-tag`)) {
            const l = box(tag);
            if ([layer.children[0], layer.children[0].children[0]].every(d => drawnAt(d.style.clipPath, (l.left + l.width / 2 - own.left) / k, (l.top + l.height / 2 - own.top) / k))) found.push(`the label ${tag.textContent.trim()} is in the dark`);
          }
        if (looking && !shown.length) found.push(`no arrow goes to ${layer.dataset.looks}`);
        for (const arrow of shown) {
          const [x, y] = arrow.dataset.tip.split(' ').map(n => own.left + n * k);
          const near = [...rings.children].map(box).some(r => x > r.left - 16 * k && x < r.right + 16 * k && y > r.top - 32 * k && y < r.bottom + 32 * k);   // past the label it may wear
          if (!near) found.push(`an arrow points at ${Math.round(x)},${Math.round(y)}, not at ${layer.dataset.looks}`);
          const l = box(arrow);
          if (l.left < -1 || l.top < -1 || l.right > innerWidth + 1 || l.bottom > innerHeight + 1) found.push(`an arrow leaves the screen: ${layer.dataset.looks}`);
          const button = document.querySelector('[data-words] > button'), b = button && box(button);
          if (b && l.left < b.right && l.right > b.left && l.top < b.bottom && l.bottom > b.top) {
            const line = arrow.children[2], length = line.getTotalLength();
            for (let at = 0; at <= length; at += 2) {
              const p = line.getPointAtLength(at), [px, py] = [own.left + p.x * k, own.top + p.y * k];
              if (px > b.left && px < b.right && py > b.top && py < b.bottom) { found.push('an arrow lies on NEXT'); break; }
            }
          }
          if (said) for (const word of said.querySelectorAll('.big')) {
            const w = box(word);
            const line = arrow.children[2], length = line.getTotalLength();
            for (let at = 0; at <= length; at += 4) {
              const p = line.getPointAtLength(at), [px, py] = [own.left + p.x * k, own.top + p.y * k];
              if (px > w.left && px < w.right && py > w.top + 2 && py < w.bottom - 2) { found.push(`an arrow crosses the words: "${said.textContent.trim()}"`); break; }
            }
          }
        }
        if ((looking || choosing) !== finger.hasAttribute('hidden')) found.push('the finger is for the one thing to tap');
        if (!looking && !choosing) {
          const [x, y] = finger.style.translate.split(' ').map(n => own.left + parseFloat(n) * k), on = box(t);
          if (x < on.left || x > on.right || y < on.top || y > on.bottom) found.push(`the finger points at ${Math.round(x)},${Math.round(y)}, not at ${JSON.stringify(on)}`);
          if (y < 0 || y > innerHeight) found.push('the fingertip is off the screen');
        }
      }
      const seen = e => getComputedStyle(e).visibility !== 'hidden' && box(e).width > 1;
      for (const card of document.querySelectorAll('.trick-area .playing-card')) {
        const c = box(card);
        for (const other of [...document.querySelectorAll('.trick-race .track, .trick-race .flag, .trick-race .now, .seat-top .seat-badge, .seat-top .seat-tag')].filter(seen)) {
          const o = box(other);
          if (o.left < c.right - 1 && o.right > c.left + 1 && o.top < c.bottom - 1 && o.bottom > c.top + 1) found.push(`${card.getAttribute('aria-label')} lies on ${other.className}: ${Math.round(Math.min(c.bottom - o.top, o.bottom - c.top))}px`);
        }
      }
      if (layer?.dataset.on === 'look') for (const flag of [...document.querySelectorAll('.trick-race .flag')].filter(seen))
        for (const ring of layer.children[1].children) {
          const [f, g] = [box(flag), box(ring)];
          if (f.top < g.top && f.bottom > g.top - 6 && f.left < g.right + 6 && f.right > g.left - 6 && !ring.style.clipPath) found.push('the border cuts through the bid on its flag');
        }
      // The next mission's lit edge: round its words' plate, clear of the sign (but for a neon sign's soft glow).
      const mission = document.querySelector('.stop.now > button');
      if (mission) {
        const [whole, plate] = [getComputedStyle(mission), getComputedStyle(mission, '::after')], m = box(mission), zoom = m.width / mission.offsetWidth;
        if (whole.outlineStyle !== 'none' || whole.boxShadow !== 'none' || whole.animationName !== 'none') found.push('the lit edge goes round the sign too');
        if (plate.outlineStyle !== 'solid' || plate.boxShadow === 'none') found.push("the mission's plate has no lit edge");
        const still = matchMedia('(prefers-reduced-motion: reduce)').matches;
        if (still !== (plate.animationName === 'none')) found.push(still ? 'the edge moves with reduced motion' : 'the edge does not pulse');
        const even = [...mission.closest('ol').children].indexOf(mission.parentElement) % 2, reach = parseFloat(plate.outlineWidth) + parseFloat(plate.outlineOffset);
        const [near, sign] = [(parseFloat(even ? plate.right : plate.left) - reach) * zoom, box(document.querySelector(`[data-stop="${mission.dataset.testid.slice(-1)}"]`))];
        if (even ? m.right - near > sign.left + 6 : m.left + near < sign.right - 6) found.push(`the lit edge lies over the sign: ${Math.round(even ? m.right - near - sign.left : sign.right - m.left - near)}px`);
      }
      const words = document.querySelectorAll('.now .name, .now .under'), finger = document.querySelector('.pointing .skin');
      if (words.length && finger) {
        const f = box(finger);
        for (const word of words) { const w = box(word); if (f.left < w.right && f.right > w.left && f.top < w.bottom && f.bottom > w.top) found.push(`the finger lies over "${word.textContent.trim()}"`); }
      }
      const corner = [...document.querySelectorAll('[data-testid=corner-bar] button')].map(box);
      for (const mine of document.querySelectorAll('.top .progress, .top .leave, .path .head'))
        if (corner.some(c => c.left < box(mine).right && c.bottom > box(mine).top && c.right > box(mine).left && c.top < box(mine).bottom)) found.push(`${mine.className} is under the corner buttons`);
      const road = document.querySelector('.path'), map = document.querySelector('.path .map');
      if (road && road.scrollHeight > Math.max(road.clientHeight, map.offsetHeight) + 1) found.push(`the drawing makes the path scroll: ${road.scrollHeight}px`);
      const labels = [...document.querySelectorAll('.stop .name, .stop .under, .path .real, .path .knows')];
      for (const label of labels) {
        const l = box(label), own = box(label.closest('button'));
        if (label.scrollWidth > label.clientWidth + 1 || l.right > own.right + 1 || l.left < own.left - 1 || l.top < own.top - 1 || l.bottom > own.bottom + 1) found.push(`"${label.textContent.trim()}" leaves its button`);
        for (const other of labels) {
          const o = box(other.closest('button'));
          if (other.closest('button') !== label.closest('button') && o.left < own.right - 2 && o.right > own.left + 2 && o.top < own.bottom - 2 && o.bottom > own.top + 2) found.push(`"${label.textContent.trim()}" lies on "${other.textContent.trim()}"`);
        }
      }
      const reward = document.querySelector('[data-testid=learn-reward] .said');
      if (reward && (box(reward).bottom > innerHeight || [...reward.children].some(e => e.scrollWidth > innerWidth))) found.push('the reward\'s words leave the screen');
      return found;
    }
    """;

  /// <summary>Everything has landed, the arrows too (drawn by the script). The glows' and the finger's own beat moves nothing that is measured, so it isn't waited for.</summary>
  private static Task SettledAsync(IPage page) =>
    page.EvaluateAsync("() => new Promise(done => setTimeout(done, 1100)).then(() => Promise.all(document.getAnimations().filter(a => a.effect?.getComputedTiming().iterations !== Infinity && !/pulse|nods|presses/.test(a.animationName ?? '')).map(a => a.finished.catch(() => null))))");

  private static async Task SaveAndCheckAsync(IPage page, string step, string viewport)
  {
    await page.Locator(Tap).First.WaitForAsync(new() { Timeout = 30_000 });
    await page.EvaluateAsync("document.fonts.ready");
    await SettledAsync(page);
    await SaveAsync(page, step, viewport);
    var found = await page.EvaluateAsync<string[]>(Problems, Tap);
    found.Should().BeEmpty($"{step} at {viewport}");
  }

  private static async Task SaveAsync(IPage page, string step, string viewport)
  {
    Directory.CreateDirectory(Screens.Directory);
    await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"{step}-{viewport}.png") });
  }

  private static async Task SaveAsync(ILocator part, string step, string viewport)
  {
    Directory.CreateDirectory(Screens.Directory);
    await part.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"{step}-{viewport}.png") });
  }
}
