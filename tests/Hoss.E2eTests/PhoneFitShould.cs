using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.E2eTests;

/// <summary>
/// The table on short and narrow phones (<see cref="Screens.Phones"/>: iPhone SE and iPhone 15 in Safari, a 360×640
/// Android, a folded Fold's 344px cover screen), in both themes. The game is driven through the API with long names
/// (Alexandra, Bob, Christopher, Dee); each stage is opened by the player who acts and must not scroll (frames 40-47 in
/// test-results/screenshots). On top of that the page is measured: the hand fits the screen, the pieces on the felt
/// (seats, bid and trick cards with their tags and names, the trump and swap choices, the totals and the race for the bid,
/// the status line) don't
/// overlap, bid labels stay inside their cards, every enabled control can be tapped (nothing paints over it), and the
/// status line, the next bidder and the partner's name are not cut short or broken mid-word. Once trump is named, the
/// trump watermark on the felt stays mostly uncovered, even under a full four-card trick, and paints over nothing.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class PhoneFitShould(HossAppFixture app)
{
  private const int MaxHands = 60;

  private static readonly string[] Themes = ["wood", "neon"];

  // What is wrong with the table as laid out now; empty when it fits. Pieces are grouped (a bid or trick spot with its
  // card, tag and name is one group) and two pieces of different groups may not overlap.
  internal const string Problems = """
    () => {
      const W = innerWidth, H = innerHeight, out = [];
      const R = e => e.getBoundingClientRect();
      const shown = e => { const r = R(e), s = getComputedStyle(e); return r.width > 0 && r.height > 0 && s.visibility !== 'hidden' && s.display !== 'none' && Number(s.opacity) > .05; };
      const id = e => e.dataset.testid ?? (e.getAttribute('aria-label') ?? e.textContent).trim().replace(/\s+/g, ' ').slice(0, 30);
      const covered = e => {
        const r = R(e);
        return [[.5, .5], [.25, .3], [.75, .3], [.25, .7], [.75, .7]].some(([x, y]) => {
          const t = document.elementFromPoint(r.left + r.width * x, r.top + r.height * y);
          return !t || !(e === t || e.contains(t));
        });
      };
      const modal = document.querySelector('[data-testid=hand-summary], [data-testid=game-info-sheet], [data-testid=leave-confirm-box]');

      // The hand: every card on the screen.
      for (const c of document.querySelectorAll('[data-testid=hand] .playing-card')) {
        const r = R(c);
        if (r.left < -1 || r.right > W + 1 || r.bottom > H + 1) out.push(`hand card ${id(c)} is off the screen (${Math.round(r.left)}..${Math.round(r.right)} of ${W})`);
      }

      if (!modal) {
        // Every enabled control can be tapped: nothing paints over it. One clipped away whole is there for the keyboard and
        // screen readers alone (HandPlaces), never for a finger.
        const outOfSight = e => getComputedStyle(e).clipPath === 'inset(50%)';
        for (const b of document.querySelectorAll('.game button:not(:disabled)'))
          if (shown(b) && !outOfSight(b) && covered(b)) out.push(`${id(b)} is covered`);

        // The felt's pieces don't overlap one another.
        const groups = [];
        const add = (group, selector) => document.querySelectorAll(selector).forEach(e => shown(e) && groups.push([group, e]));
        add('seat', '[data-testid^=seat-badge-]');
        add('replace', '[data-testid^=replace-seat-], [data-testid=replace-level]');
        add('tricks', '.game [data-testid=tricks-line]');
        add('totals', '[data-testid=total-us], [data-testid=total-them]');
        add('race', '[data-testid=race-cell], [data-testid=race-flag], [data-testid=race-words]');
        add('order', '[data-testid=bid-order]');
        for (const slot of document.querySelectorAll('[data-testid=bid-cards] [data-place], [data-testid=trick-area] > [data-place]'))
          slot.querySelectorAll('.bid-card, .tag, .label, .next, .playing-card, .placeholder, [data-testid=card-tag]').forEach(e => shown(e) && groups.push([slot.dataset.testid, e]));
        add('trump', '[data-testid=trump-title], [data-testid=trump-bid]');
        add('suits', '[data-testid^=trump-suit-]');
        add('asks', '[data-testid^=ask-]');
        add('swap', '[data-testid=exchange-ask] > :not(.suits):not(button), [data-testid=exchange-give] > *, [data-testid=exchange-waiting] > *');
        add('status', '[data-testid=my-badge], [data-testid=status], [data-testid=status-detail]');
        add('my-bid', '.my-bid [data-testid=won-bid]');
        add('hand', '[data-testid=hand] .playing-card');
        add('actions', '.actions button');
        add('top', '[data-testid=first-to], [data-testid=game-info], [data-testid=corner-bar]');
        add('leave', '[data-testid=leave-game]');
        for (let i = 0; i < groups.length; i++) for (let j = i + 1; j < groups.length; j++) {
          const [ga, a] = groups[i], [gb, b] = groups[j];
          if (ga === gb || a.contains(b) || b.contains(a)) continue;
          const x = R(a), y = R(b);
          const w = Math.min(x.right, y.right) - Math.max(x.left, y.left), h = Math.min(x.bottom, y.bottom) - Math.max(x.top, y.top);
          if (w > 2 && h > 2) out.push(`${ga} ${id(a)} overlaps ${gb} ${id(b)} (${Math.round(w)}x${Math.round(h)})`);
        }
      }

      // A bid's words stay inside its card.
      for (const card of document.querySelectorAll('[data-testid=bid-cards] .bid-card')) {
        const c = R(card);
        for (const e of card.querySelectorAll('.value, .caption')) {
          const b = R(e);
          if (e.scrollWidth > e.clientWidth + 1 || b.left < c.left - 1 || b.right > c.right + 1 || b.top < c.top - 1 || b.bottom > c.bottom + 1)
            out.push(`bid "${e.textContent.trim()}" spills out of its card`);
        }
      }

      // Text is never cut short or broken inside a word.
      for (const e of document.querySelectorAll('[data-testid=status], [data-testid=bid-next], [data-testid=table-seat-top] .name, [data-testid=race-words]')) {
        if (!shown(e)) continue;
        if (e.scrollHeight > e.clientHeight + 1 || e.scrollWidth > e.clientWidth + 1) out.push(`"${e.textContent.trim()}" is cut short`);
        const walker = document.createTreeWalker(e, NodeFilter.SHOW_TEXT);
        for (let n = walker.nextNode(); n; n = walker.nextNode())
          for (const m of n.textContent.matchAll(/\S+/g)) {
            const range = document.createRange();
            range.setStart(n, m.index);
            range.setEnd(n, m.index + m[0].length);
            const lines = new Set([...range.getClientRects()].filter(r => r.width > 1).map(r => Math.round(r.top)));
            if (lines.size > 1) out.push(`"${m[0]}" in "${e.textContent.trim()}" breaks across lines`);
          }
      }
      return out;
    }
    """;

  [Fact]
  public async Task FitTheBidsOnTheFelt()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);

    // Pass, then 2: the next bidder's pad offers the rest.
    foreach (var bid in new[] { "Pass", "Two" })
      await BidAsync(api, code, ids, bid);
    var game = await GameAsync(api, code);
    await CaptureAsync("40-phone-bidding", Table(code, ids[game.CurrentSeat!.Value]), page =>
      page.Locator("[data-testid=bid-pad]").WaitForAsync());

    // A Hoss: another player answers it with Double Hoss or a pass, the tallest pad there is.
    await BidAsync(api, code, ids, "Hoss");
    game = await GameAsync(api, code);
    await CaptureAsync("40-phone-bidding-hoss", Table(code, ids[game.CurrentSeat!.Value]), page =>
      page.Locator("[data-testid=bid-DoubleHoss]").WaitForAsync());

    // The caller waits: the spots of the other three, asked at the same time, name them.
    await CaptureAsync("40-phone-bidding-waiting", Table(code, ids[game.Bids[^1].Seat]), async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=bid-next]")).ToHaveCountAsync(3);
      await Assertions.Expect(page.Locator("[data-testid=bid-next]").First).ToContainTextAsync("BIDS NEXT");
    });
  }

  [Fact]
  public async Task FitNamingTrump()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    foreach (var bid in new[] { "Four", "Pass", "Pass", "Pass" })
      await BidAsync(api, code, ids, bid);
    var picker = (await GameAsync(api, code)).CurrentSeat!.Value;

    await CaptureAsync("41-phone-trump", Table(code, ids[picker]), async page =>
    {
      await page.ClickAsync("[data-testid=trump-suit-Hearts]", new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=confirm-trump]")).ToBeEnabledAsync();
    });
  }

  [Fact]
  public async Task FitTheHossSwap()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);

    // Seat 1 deals; Christopher and Dee pass, Alexandra goes Hoss, both opponents pass; she names spades.
    foreach (var bid in new[] { "Pass", "Pass", "Hoss", "Pass", "Pass", "Pass" })
      await BidAsync(api, code, ids, bid);
    await PostAsync(api, $"/api/games/{code}/players/{ids[0]}/trump", new { suit = "Spades" });

    // The ask defaults to the best trump: the card to give up is all there is to pick.
    await CaptureAsync("42-phone-swap-ask", Table(code, ids[0]), async page =>
    {
      await Screens.AssertTrumpMarkClearAsync(page, "the Hoss swap");
      await page.Locator("[data-testid=hand] button[data-testid^=card-]").Last.ClickAsync(new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=swap]")).ToBeEnabledAsync();
    });

    // Every other ask can be tapped behind the quiet link (the trump pill once sat on BEST ♠), and the card to give up
    // too; the frame keeps the other asks open.
    await CaptureAsync("42-phone-swap-ask-other", Table(code, ids[0]), async page =>
    {
      foreach (var ask in new[] { "Spades", "Hearts", "Diamonds", "Clubs", "best-card" })
      {
        await page.ClickAsync("[data-testid=ask-other]", new() { Timeout = 5_000 });
        await page.ClickAsync($"[data-testid=ask-{ask}]", new() { Timeout = 5_000 });
      }
      await page.ClickAsync("[data-testid=ask-other]", new() { Timeout = 5_000 });
      await page.Locator("[data-testid=hand] button[data-testid^=card-]").Last.ClickAsync(new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=swap]")).ToBeEnabledAsync();
    });

    var hand = (await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={ids[0]}"))).Hand;
    // The E2E deal is seeded (#122), so Christopher holds a spade: his best one is suggested and GIVE is ready at once.
    // (Unseeded, a partner holding no trump had no suggestion, and GIVE stayed disabled until he picked a card.)
    await PostAsync(api, $"/api/games/{code}/players/{ids[0]}/partner-card", new { request = "BestOf", suit = "Spades", discard = hand[^1] });

    // Christopher gives: his whole status line is there, the partner's name included.
    await CaptureAsync("43-phone-swap-give", Table(code, ids[2]), page =>
      Assertions.Expect(page.Locator("[data-testid=give]")).ToBeEnabledAsync());
  }

  [Fact]
  public async Task FitTrickPlayWithTheWinningTagOnTheFelt()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    foreach (var bid in new[] { "Two", "Pass", "Pass", "Pass" })
      await BidAsync(api, code, ids, bid);
    var bidder = (await GameAsync(api, code)).CurrentSeat!.Value;
    await PostAsync(api, $"/api/games/{code}/players/{ids[bidder]}/trump", new { suit = "Spades" });

    // Trump just named: the bid winner leads, the watermark on an empty felt.
    await CaptureAsync("44-phone-trump-named", Table(code, ids[bidder]), page =>
      Screens.AssertTrumpMarkClearAsync(page, "trump just named"));

    // Two cards in: the winning one's partner sees it across the felt, at the top.
    for (var i = 0; i < 2; i++)
      await PlayAnyCardAsync(api, code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]);
    var trick = (await GameAsync(api, code)).CurrentTrick!;
    var winner = trick.Plays[Trumps.WinningPlay([.. trick.Plays.Select(p => p.Card)], Suit.Spades)].Seat;
    await CaptureAsync("44-phone-trick-top-winning", Table(code, ids[(winner + 2) % 4]), page =>
      Assertions.Expect(page.Locator("[data-testid=trick-top] [data-testid=card-tag]")).ToContainTextAsync("WINNING"));

    // Your turn with a card picked.
    await CaptureAsync("44-phone-trick-select", Table(code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]), async page =>
    {
      await page.Locator("[data-testid=hand] button[data-state=normal]").First.ClickAsync(new() { Timeout = 5_000 });
      await Assertions.Expect(page.Locator("[data-testid=play]")).ToBeEnabledAsync();
    });

    // A full trick on the felt, from the last player's seat.
    for (var i = 0; i < 1; i++)
      await PlayAnyCardAsync(api, code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]);
    await CaptureAsync("44-phone-trick-full", Table(code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]), page =>
      Assertions.Expect(page.Locator("[data-testid=trick-area] [data-place] .playing-card")).ToHaveCountAsync(3));

    // The fourth card: all four cards of the trick on the felt (taken, until the next lead), and the trump still shows.
    await PlayAnyCardAsync(api, code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]);
    await CaptureAsync("44-phone-trick-four", Table(code, ids[(await GameAsync(api, code)).CurrentSeat!.Value]), async page =>
    {
      await Assertions.Expect(page.Locator(".felt [data-testid=trick-area] [data-place] .playing-card")).ToHaveCountAsync(4);
      await Screens.AssertTrumpMarkClearAsync(page, "a full four-card trick");
    });
  }

  /// <summary>
  /// Bot name tags on phones (#334): at a table against bots (Ada, Bix, Cleo, Dot) the three bots' seat badges are drawn
  /// larger on phone screens held upright (iPhone 15 393x852, iPhone SE, a 360x640 Android, a folded Fold's cover screen),
  /// in both themes: at least 18px text in a badge at least 40px tall. Every bot name, Cleo included, is shown whole
  /// (none cut to "Cl…"), every badge stays wholly on the screen, and nothing on the felt overlaps
  /// (<see cref="Problems"/>). Tablets held upright already draw larger badges and keep theirs.
  /// </summary>
  [Theory]
  [InlineData("iphone-15", 393, 852, "wood")]
  [InlineData("iphone-15", 393, 852, "neon")]
  [InlineData("iphone-se", 375, 667, "wood")]
  [InlineData("android-small", 360, 640, "neon")]
  [InlineData("fold", 344, 882, "wood")]
  public async Task ShowLargerBotNameTagsOnPhones(string device, int width, int height, string theme)
  {
    using var api = app.Api();
    var (code, player) = await TableAgainstBotsAsync(api);

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, $"48-phone-bot-name-tags-{theme}", Table(code, player), async page =>
    {
      await page.Locator("[data-testid=table]").WaitForAsync();
      // The bots deal and bid on their own: a moment with no animation running (the rest between the deal and the
      // bidding) is not the end, and the next bid popping in overlapped the top seat while it grew (#348). Measure once
      // it is Alexandra's bid: the bots wait for her, so the table stands still.
      await page.Locator("[data-testid=status].your-move").WaitForAsync();
      await page.EvaluateAsync("document.fonts.ready");
      await page.WaitForFunctionAsync(Settled);
      var tags = await page.EvaluateAsync<JsonElement>(BotNameTags);
      var badges = tags.GetProperty("badges").EnumerateArray().ToList();
      badges.Should().HaveCount(3, $"the three bots sit around the felt on a {device}");
      foreach (var badge in badges)
      {
        var name = badge.GetProperty("name").GetString();
        badge.GetProperty("bot").GetBoolean().Should().BeTrue($"{name} is a bot");
        badge.GetProperty("font").GetDouble().Should().BeGreaterThanOrEqualTo(18, $"{name}'s name tag is comfortably readable on a {device} ({width}x{height}, {theme})");
        badge.GetProperty("height").GetDouble().Should().BeGreaterThanOrEqualTo(40, $"{name}'s name tag is comfortably readable on a {device} ({width}x{height}, {theme})");
        badge.GetProperty("cut").GetBoolean().Should().BeFalse($"{name}'s name is shown whole on a {device}");
        badge.GetProperty("onScreen").GetBoolean().Should().BeTrue($"{name}'s name tag is wholly on the screen of a {device}");
      }
      string.Join(Environment.NewLine, await page.EvaluateAsync<string[]>(Problems))
        .Should().BeEmpty($"the larger bot name tags overlap nothing on a {device} ({theme})");
    }, [(device, width, height)], theme);
  }

  // The bots' seat badges around the felt: their name, text size and height as drawn, whether the name is cut short
  // (ellipsis), and whether the badge is wholly on the screen.
  private const string BotNameTags = """
    () => ({
      badges: [...document.querySelectorAll('.seat .seat-badge')].filter(b => b.getBoundingClientRect().width > 0).map(b => {
        const r = b.getBoundingClientRect(), n = b.querySelector('.name');
        return {
          name: n?.textContent.trim() ?? '',
          bot: !!b.querySelector('.bot-marker'),
          font: parseFloat(getComputedStyle(b).fontSize) * (parseFloat(getComputedStyle(b).zoom) || 1),
          height: r.height,
          cut: n ? n.scrollWidth > n.clientWidth + 1 : false,
          onScreen: r.left >= -0.5 && r.right <= innerWidth + 0.5 && r.top >= -0.5 && r.bottom <= innerHeight + 0.5,
        };
      }),
    })
    """;

  /// <summary>A new table where Alexandra plays against three bots (her partner and both opponents), dealt.</summary>
  private static async Task<(int Code, int Player)> TableAgainstBotsAsync(HttpClient api)
  {
    var code = await CreateGameAsync(api);
    var me = await PostAsync(api, $"/api/games/{code}/players", new { name = "Alexandra", team = "NorthSouth" });
    var player = me.GetProperty("playerId").GetInt32();
    foreach (var team in new[] { "NorthSouth", "EastWest", "EastWest" })
      await PostAsync(api, $"/api/games/{code}/players/{player}/bots", new { team, level = "Medium" });
    await PostAsync(api, $"/api/games/{code}/players/{player}/ready", null);
    return (code, player);
  }

  [Fact]
  public async Task BringTheLeaveConfirmationIntoView()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    await CaptureAsync("45-phone-leave-confirm", Table(code, ids[0]), async page =>
    {
      await page.ClickAsync("[data-testid=leave-game]");
      await Assertions.Expect(page.Locator("[data-testid=leave-cancel]")).ToBeInViewportAsync(new() { Ratio = 1 });
      await Assertions.Expect(page.Locator("[data-testid=leave-confirm]")).ToBeInViewportAsync(new() { Ratio = 1 });
    });
  }

  [Fact]
  public async Task FitTheHandSummaryAndTheWonScreen()
  {
    using var api = app.Api();
    var (code, ids) = await SeatAsync(api);

    await PlayHandAsync(api, code, ids);
    await CaptureAsync("46-phone-hand-summary", Table(code, ids[0]), async page =>
    {
      await page.Locator("[data-testid=hand-summary]").WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToBeHiddenAsync();   // nothing of the table peeks between its panels
    });

    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(MaxHands, "North-South bids one every hand, so they reach 31 long before this");
      await PlayHandAsync(api, code, ids);
    }

    await CaptureAsync("47-phone-game-won", Table(code, ids[0]), async page =>
    {
      await page.Locator("[data-testid=history-row]").Last.WaitForAsync();
      var spill = await page.EvaluateAsync<string[]>("""
        () => [...document.querySelectorAll('[data-testid=hand-history] th, [data-testid=hand-history] td')].filter(c => {
          const r = c.getBoundingClientRect(), box = document.querySelector('[data-testid=hand-history]').getBoundingClientRect();
          return r.right > box.right + 1 || r.right > innerWidth;
        }).map(c => c.textContent.trim())
        """);
      spill.Should().BeEmpty($"the hand-by-hand table fits its box at {page.ViewportSize!.Width}px");
      await Screens.AssertSparklesClearOfTheTitleAsync(page);
    });
  }

  [Fact]
  public async Task KeepTheCornerBarOffTheBackToYourGameCard()
  {
    using var api = app.Api();
    var (code, ids) = await DealAsync(api);
    var seat = new Dictionary<string, string> { ["hoss-seat"] = SeatBook.Stored(code, ids[0]) };

    // The landing page itself may still scroll on the shortest phones; the corner bar (sound, settings, feedback) must
    // still cover nothing.
    foreach (var theme in Themes)
      foreach (var (name, width, height) in Screens.Phones)
      {
        await using var context = await app.Browser.NewContextAsync(new()
        {
          BaseURL = app.BaseUrl,
          ViewportSize = new() { Width = width, Height = height },
          ReducedMotion = ReducedMotion.Reduce,
        });
        await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}'); localStorage.setItem('hoss-seat', {JsonSerializer.Serialize(seat["hoss-seat"])});");
        var page = await context.NewPageAsync();
        await page.GotoAsync("/");
        await page.Locator("[data-testid=resume-strip]").WaitForAsync();
        var check = await page.EvaluateAsync<JsonElement>(FeedbackShould.Guard, FeedbackShould.Corner);
        check.GetProperty("covered").EnumerateArray().Select(e => e.GetString())
          .Should().BeEmpty($"the corner bar covers nothing on the landing page at {name} {width}x{height} ({theme})");
      }
  }

  /// <summary>Captures the screen at the phone viewports in both themes and checks the table fits (<see cref="Problems"/>).</summary>
  private async Task CaptureAsync(string step, string path, Func<IPage, Task> ready)
  {
    foreach (var theme in Themes)
      await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"{step}-{theme}", path, async page =>
      {
        await ready(page);
        await page.EvaluateAsync("document.fonts.ready");
        await page.WaitForFunctionAsync(Settled);   // a card still flying in from its seat is not where it lands
        var problems = await page.EvaluateAsync<string[]>(Problems);
        string.Join(Environment.NewLine, problems).Should().BeEmpty($"{step} fits a {page.ViewportSize!.Width}x{page.ViewportSize.Height} phone ({theme})");
      }, theme, viewports: Screens.Phones);
  }

  /// <summary>True once no finite animation (a card arriving, a deal, a scene) is still running.</summary>
  internal const string Settled =
    "() => document.getAnimations().every(a => a.playState !== 'running' || a.effect?.getComputedTiming().iterations === Infinity)";

  private static string Table(int code, int playerId) => $"/games/{code}/play?playerId={playerId}";

  /// <summary>A new game with Alexandra, Bob, Christopher and Dee seated (seats 0-3) and ready.</summary>
  internal static async Task<(int Code, Dictionary<int, int> Ids)> SeatAsync(HttpClient api)
  {
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();   // seat → player id
    foreach (var (name, team) in new[] { ("Alexandra", "NorthSouth"), ("Bob", "EastWest"), ("Christopher", "NorthSouth"), ("Dee", "EastWest") })
    {
      var joined = await PostAsync(api, $"/api/games/{code}/players", new { name, team });
      ids[joined.GetProperty("seat").GetInt32()] = joined.GetProperty("playerId").GetInt32();
    }
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);
    return (code, ids);
  }

  /// <summary><see cref="SeatAsync"/>, and the first hand dealt.</summary>
  internal static async Task<(int Code, Dictionary<int, int> Ids)> DealAsync(HttpClient api)
  {
    var (code, ids) = await SeatAsync(api);
    var game = await GameAsync(api, code);
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });
    return (code, ids);
  }

  /// <summary>The seat whose turn it is bids <paramref name="bid"/>.</summary>
  internal static async Task BidAsync(HttpClient api, int code, IReadOnlyDictionary<int, int> ids, string bid)
  {
    var game = await GameAsync(api, code);
    await PostAsync(api, $"/api/games/{code}/players/{ids[game.CurrentSeat!.Value]}/bids", new { bid });
  }

  /// <summary>Deals (if needed), bids (North-South one, the others pass), names spades and plays six tricks through the API.</summary>
  internal static async Task PlayHandAsync(HttpClient api, int code, IReadOnlyDictionary<int, int> ids)
  {
    for (var step = 0; step < 100; step++)
    {
      var game = await GameAsync(api, code);
      var seat = game.CurrentSeat ?? -1;
      switch (game.Stage)
      {
        case GameStage.ReadyToDeal when step == 0:
          await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });
          break;
        case GameStage.Bidding:
          var ours = new Seat(seat).Team == Team.NorthSouth && game.Bids.All(b => new Seat(b.Seat).Team != Team.NorthSouth || b.Bid == Bid.Pass);
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = ours ? "One" : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = "Spades" });
          break;
        case GameStage.Playing:
          await PlayAnyCardAsync(api, code, ids[seat]);
          break;
        default:
          return;
      }
    }

    throw new InvalidOperationException("The hand did not finish.");
  }

  /// <summary>Plays the first card of the player's hand that the server accepts (a 400 changes nothing).</summary>
  internal static async Task PlayAnyCardAsync(HttpClient api, int code, int playerId)
  {
    var mine = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={playerId}"));
    foreach (var card in mine.Hand)
    {
      using var response = await api.PostAsJsonAsync($"/api/games/{code}/players/{playerId}/cards", new { card });
      if (response.IsSuccessStatusCode)
        return;
      response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    throw new InvalidOperationException($"No card of player {playerId} could be played.");
  }

  private static async Task<int> CreateGameAsync(HttpClient api)
  {
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await api.PostAsync("/api/games", null);
      if (response.StatusCode != HttpStatusCode.Conflict)
        return (await ReadAsync<JsonElement>(response)).GetProperty("gameId").GetInt32();
    }

    throw new InvalidOperationException("Couldn't create a game.");
  }

  internal static async Task<GameResponse> GameAsync(HttpClient api, int code) =>
    await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));

  internal static async Task<JsonElement> PostAsync(HttpClient api, string path, object? body)
  {
    using var response = body is null ? await api.PostAsync(path, null) : await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }

  internal static async Task<T> ReadAsync<T>(HttpResponseMessage response)
  {
    using (response)
    {
      response.EnsureSuccessStatusCode();
      return (await response.Content.ReadFromJsonAsync<T>())!;
    }
  }
}
