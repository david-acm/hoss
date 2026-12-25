using System.Net;
using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Features.QuickReactions;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;
using Hoss.Ui.Table;

namespace Hoss.E2eTests;

/// <summary>
/// The table's shouts in a real browser. Four players sit down through the API and Bob (seat 1) deals; Alice
/// (seat 0) watches. Her partner Carol goes Hoss: Dave, on Alice's right, answers it in a bubble by his seat.
/// Dave passes and Bob overcalls with a Double Hoss: the table bursts out in the centre. Frames in both themes at
/// the three viewports, taken while the bubble holds.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class ReactionsShould(HossAppFixture app)
{
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ShoutByTheSeatAndBurstOutInTheCentre(string theme)
  {
    using var api = app.Api();
    var suffix = theme == "wood" ? "" : "-neon";

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"09-reaction-seat{suffix}", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await OpenAsAliceAsync(page, code, ids);

      await PostAsync(api, $"/api/games/{code}/players/{ids[2]}/bids", new { bid = "Hoss" });

      await Assertions.Expect(page.Locator("[data-testid=reaction][data-spot=right]")).ToBeVisibleAsync();
    }, theme);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"10-reaction-centre{suffix}", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await PostAsync(api, $"/api/games/{code}/players/{ids[2]}/bids", new { bid = "Hoss" });
      await PostAsync(api, $"/api/games/{code}/players/{ids[3]}/bids", new { bid = "Pass" });
      await OpenAsAliceAsync(page, code, ids);

      await PostAsync(api, $"/api/games/{code}/players/{ids[1]}/bids", new { bid = "DoubleHoss" });

      var burst = page.Locator("[data-testid=reaction][data-spot=centre]");
      await Assertions.Expect(burst).ToBeVisibleAsync();
      await Assertions.Expect(burst).ToHaveAttributeAsync("data-kind", "DoubleHoss");
    }, theme);
  }

  [Fact]
  public async Task ShoutOverTheHandSummary()
  {
    using var api = app.Api();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "11-reaction-hand-end", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      var last = await PlayAllButTheLastCardAsync(api, code, ids);
      await SeatBook.RememberIn(page, $"/games/{code}/play?playerId={ids[0]}");
      await page.GotoAsync($"/games/{code}/play?playerId={ids[0]}");
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Playing");

      await PlayAnyCardAsync(api, code, last);

      await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync(new() { Timeout = 15_000 });   // the last trick, then the 3.0s felt dwell
      await Assertions.Expect(page.Locator("[data-testid=reaction]").First).ToBeVisibleAsync();
    });
  }

  /// <summary>
  /// A Hoss hand always ends in a centre burst (set, or a clean sweep). It bursts high, clear of the hand summary,
  /// and must also clear the top seat's badge at every size.
  /// </summary>
  [Fact]
  public async Task BurstAtTheEndOfAHandClearOfTheTopSeat()
  {
    using var api = app.Api();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "12-reaction-hoss-end", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await OpenAsAliceAsync(page, code, ids);
      await PlayAHossHandAsync(api, code, ids);

      await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync(new() { Timeout = 15_000 });   // the last trick, then the 3.0s felt dwell
      var burst = page.Locator("[data-testid=reaction][data-spot=centre]");
      await Assertions.Expect(burst).ToBeVisibleAsync();

      var shout = (await burst.BoundingBoxAsync())!;
      var badge = (await page.Locator("[data-testid=seat-badge-2]").BoundingBoxAsync())!;
      var overlaps = shout.X < badge.X + badge.Width && badge.X < shout.X + shout.Width
        && shout.Y < badge.Y + badge.Height && badge.Y < shout.Y + shout.Height;
      overlaps.Should().BeFalse($"the burst ({shout.X},{shout.Y} {shout.Width}x{shout.Height}) must not cover the top seat's badge ({badge.X},{badge.Y} {badge.Width}x{badge.Height})");
    });
  }

  /// <summary>
  /// A seat with none of the suit led trumps it and says so ("I don't have a ♠!") in a bubble by its seat, the suit drawn
  /// in the body face, inside its bubble and on the table. North-South bids one with <paramref name="trump"/> and
  /// everyone plays a legal card, keeping their trumps, until a seat trumps a suit it has none of.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task SayWhichSuitASeatHasNoneOf(string theme)
  {
    using var api = app.Api();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"16-reaction-void-{theme}", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await OpenAsAliceAsync(page, code, ids);
      await BidOneAsync(api, code, ids, VoidTrump);

      await PlayUntilATrumpOnASuitLedAsync(api, code, ids);

      var bubble = page.Locator("[data-testid=reaction][data-kind=Void]");
      await Assertions.Expect(bubble).ToBeVisibleAsync();
      await Assertions.Expect(bubble.Locator(".suit-glyph")).ToHaveCountAsync(1);
      await Assertions.Expect(bubble).ToContainTextAsync("I don't have a");
      (await bubble.EvaluateAsync<bool>(FitsTheTable)).Should().BeTrue("the shout stays inside its bubble and on the table");
      // A card that has just landed may still slide in under it: wait for the table to settle (the bubble holds 1.8 s).
      var settled = page.WaitForFunctionAsync(CardsClear, await bubble.ElementHandleAsync(), new() { Timeout = 1500 });
      (await settled.ContinueWith(t => t.IsCompletedSuccessfully)).Should().BeTrue(
        $"the shout comes mid-trick: the cards on the felt stay readable (covered at {page.ViewportSize!.Width}x{page.ViewportSize.Height}: "
        + string.Join(", ", await bubble.EvaluateAsync<string[]>(CardsCovered)) + ")");
    }, theme);
  }

  /// <summary>
  /// Dave (East-West) goes Hoss and Alice's team takes a trick off him: the table bursts out in a cheer from her side
  /// ("We got 'em!") over the hand summary.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task CheerAsATeamWhenWeSetThem(string theme)
  {
    using var api = app.Api();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"17-reaction-we-set-them-{theme}", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await OpenAsAliceAsync(page, code, ids);
      await PlayAHossHandAsync(api, code, ids, lone: 3, SetTrump);

      await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync(new() { Timeout = 15_000 });   // the last trick, then the 3.0s felt dwell
      var burst = page.Locator("[data-testid=reaction][data-spot=centre]");
      await Assertions.Expect(burst).ToBeVisibleAsync();
      await Assertions.Expect(burst).ToHaveAttributeAsync("data-kind", "Set");
      await Assertions.Expect(burst).ToHaveClassAsync(new System.Text.RegularExpressions.Regex(@"\bcheer\b"));
    }, theme);
  }

  /// <summary>The trumps that, on the seeded deck, bring each moment about (see the tests above).</summary>
  private const string VoidTrump = "Spades", SetTrump = "Spades";

  /// <summary>Whether a bubble covers no card (<see cref="CardsCovered"/>).</summary>
  private const string CardsClear = "bubble => (" + CardsCovered + ")(bubble).length === 0";

  /// <summary>The cards on the felt (or in the hand) that a bubble, drawn unrotated, covers.</summary>
  private const string CardsCovered = """
    bubble => {
      bubble.style.transform = 'var(--shift)';
      const b = bubble.getBoundingClientRect();
      const covered = [...document.querySelectorAll('.playing-card')].filter(c => {
        const r = c.getBoundingClientRect();
        return r.width > 1 && r.left < b.right && b.left < r.right && r.top < b.bottom && b.top < r.bottom;
      }).map(c => c.getAttribute('aria-label') ?? c.textContent.trim());
      bubble.style.transform = '';
      return covered;
    }
    """;

  /// <summary>Whether a bubble's words stay inside it and the bubble (unrotated, once it has popped in) on the shouts' layer.</summary>
  private const string FitsTheTable = """
    async bubble => {
      await Promise.all(bubble.getAnimations().map(a => a.finished));
      const table = document.querySelector('[data-testid=reactions]').getBoundingClientRect();
      bubble.style.transform = 'var(--shift)';
      const box = bubble.getBoundingClientRect();
      const style = getComputedStyle(bubble);
      const past = parseFloat(style.paddingLeft) + bubble.querySelector('.words').offsetWidth - bubble.clientWidth;
      const fits = past <= 0.5 && box.left >= table.left - 0.5 && box.right <= table.right + 0.5;
      bubble.style.transform = '';
      return fits;
    }
    """;

  [Fact]
  public async Task OnlyFadeUnderReducedMotion()
  {
    using var api = app.Api();
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl, ReducedMotion = ReducedMotion.Reduce });
    var page = await context.NewPageAsync();
    var (code, ids) = await DealtGameAsync(api);
    await OpenAsAliceAsync(page, code, ids);

    await PostAsync(api, $"/api/games/{code}/players/{ids[2]}/bids", new { bid = "Hoss" });

    var bubble = page.Locator("[data-testid=reaction]");
    await Assertions.Expect(bubble).ToBeVisibleAsync();
    (await bubble.EvaluateAsync<string>("e => getComputedStyle(e).animationName")).Should().StartWith("reaction-fade");
  }

  /// <summary>
  /// Every shout a seat can say, at every seat spot, in both themes and at every supported size (the three viewports
  /// and the small phones): the words (and an emoji after them) stay inside their bubble and the bubble stays on the
  /// table. A long shout wraps to a second line rather than running out of its bubble or off the screen. Each bubble
  /// is drawn with the real markup, CSS and fonts (a copy of a live shout, given the shout and the spot), one at a
  /// time. The frame shows the longest shouts at the side seats and at yours.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepEveryShoutInsideItsBubble(string theme)
  {
    using var api = app.Api();
    var shouts = SeatWords.SelectMany(list => list.Shouts).Distinct().Select(Staged).ToArray();
    var longest = SeatWords.SelectMany(list => list.Shouts).OrderByDescending(s => s.Text.Length).Take(3).Select(Staged).ToArray();
    var misses = new List<string>();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"13-reaction-long-{theme}", "/", async page =>
    {
      await StageAsync(api, page);

      var size = page.ViewportSize!;
      foreach (var miss in await page.EvaluateAsync<string[]>("s => window.__fits(['left', 'right', 'top', 'bottom'], s)", shouts))
        misses.Add($"{theme} {size.Width}x{size.Height}: {miss}");

      await page.EvaluateAsync("s => { window.__hideLive(); window.__shout('left', 'groan', s[0]); window.__shout('right', 'tease', s[1]); window.__shout('bottom', 'cheer', s[2]); }", longest);
    }, theme, viewports: [.. Screens.Viewports, .. Screens.Phones]);

    string.Join(Environment.NewLine, misses).Should().BeEmpty("a shout must fit its bubble and the bubble the table");
  }

  /// <summary>
  /// Shouts with an emoji, drawn with the real markup, CSS and the system's colour-emoji face: words with an emoji
  /// after them and an emoji alone by the seats, then an emoji alone bursting out in the centre.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task ShowEmojiInTheShouts(string theme)
  {
    using var api = app.Api();
    object[] seats = [Staged(Shout.Say("My poor card!", "😭")), Staged(Shout.Only("😎", "Too cool!")), Staged(Shout.Say("Told you so!", "😏"))];

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"14-reaction-emoji-{theme}", "/", async page =>
    {
      await StageAsync(api, page);
      await page.EvaluateAsync("s => { window.__hideLive(); window.__shout('left', 'groan', s[0]); window.__shout('right', 'cheer', s[1]); window.__shout('bottom', 'cheer', s[2]); }", seats);
      await Assertions.Expect(page.Locator("[data-staged] .emoji")).ToHaveCountAsync(2);
      await Assertions.Expect(page.Locator("[data-staged].solo [role=img]")).ToHaveAttributeAsync("aria-label", "Too cool!");
    }, theme);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"15-reaction-emoji-burst-{theme}", "/", async page =>
    {
      await StageAsync(api, page);
      await page.EvaluateAsync("s => { window.__hideLive(); window.__shout('centre', 'cheer', s); }", Staged(Shout.Only("🎉", "Party time!")));
      await Assertions.Expect(page.Locator("[data-staged].burst.solo")).ToBeVisibleAsync();
    }, theme);
  }

  /// <summary>
  /// The shouts in Spanish (Table/SpanishShouts): at a table in Spanish, every shout a seat can say (the moments', the
  /// season's, the bots' and the quick reactions') fits its bubble at every spot, on the phones too; the frames show the
  /// longest ones by the seats and an emoji burst, for the owner's review.
  /// </summary>
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task KeepEverySpanishShoutInsideItsBubble(string theme)
  {
    using var spanish = app.WithFeature(HossFeatures.Spanish);
    using var api = app.Api();
    var said = SeatWords.SelectMany(list => list.In(Hoss.Ui.Theme.Season.Christmas, Hoss.Ui.Text.Language.Spanish).Shouts)
      .Concat(BotVoices.All.SelectMany(v => v.LinesIn(Hoss.Ui.Text.Language.Spanish).Values).SelectMany(l => l.Shouts))
      .Concat(QuickReactions.All.Select(id => QuickReactionWords.ShoutOf(id, Hoss.Ui.Text.Language.Spanish)!))
      .Distinct().ToArray();
    var shouts = said.Select(Staged).ToArray();
    var longest = said.OrderByDescending(s => s.Text.Length).Take(3).Select(Staged).ToArray();
    var misses = new List<string>();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"es-reaction-long-{theme}", "/", async page =>
    {
      await StageAsync(api, page);
      (await page.EvaluateAsync<string>("document.documentElement.lang")).Should().Be("es");

      var size = page.ViewportSize!;
      foreach (var miss in await page.EvaluateAsync<string[]>("s => window.__fits(['left', 'right', 'top', 'bottom'], s)", shouts))
        misses.Add($"{theme} {size.Width}x{size.Height}: {miss}");

      await page.EvaluateAsync("s => { window.__hideLive(); window.__shout('left', 'groan', s[0]); window.__shout('right', 'tease', s[1]); window.__shout('bottom', 'cheer', s[2]); }", longest);
    }, theme, InSpanish, viewports: [.. Screens.Viewports, .. Screens.Phones]);

    object[] seats =
    [
      Staged(SpanishShouts.Of(TrumpedWords.Victim).Shouts.Single(s => s.Emoji == "😭")),
      Staged(QuickReactionWords.ShoutOf(QuickReactions.SorryPartner, Hoss.Ui.Text.Language.Spanish)!),
      Staged(SpanishShouts.Of(TrickWords.Winner).Shouts.Single(s => s.Emoji == "😏")),
    ];
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"es-reaction-emoji-{theme}", "/", async page =>
    {
      await StageAsync(api, page);
      await page.EvaluateAsync("s => { window.__hideLive(); window.__shout('left', 'groan', s[0]); window.__shout('top', 'groan', s[1]); window.__shout('bottom', 'cheer', s[2]); }", seats);
    }, theme, InSpanish, viewports: [Screens.Viewports[0], .. Screens.Phones]);

    // The owner's own lines, the single long words at your own bubble on the small phones.
    object[] owners = [Staged("¡Pamplinas!"), Staged("¡Grosero!"), Staged("¡Miércoles!")];
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"es-reaction-owner-{theme}", "/", async page =>
    {
      await StageAsync(api, page);
      await page.EvaluateAsync("s => { window.__hideLive(); window.__shout('left', 'groan', s[0]); window.__shout('top', 'groan', s[1]); window.__shout('bottom', 'groan', s[2]); }", owners);
    }, theme, InSpanish, viewports: [Screens.Viewports[0], .. Screens.Phones]);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"es-reaction-burst-{theme}", "/", async page =>
    {
      await StageAsync(api, page);
      await page.EvaluateAsync("s => { window.__hideLive(); window.__shout('centre', 'cheer', s); }",
        Staged(SpanishShouts.Of(SetWords.Theirs).Shouts.First()));
    }, theme, InSpanish, viewports: [Screens.Viewports[0]]);

    string.Join(Environment.NewLine, misses).Should().BeEmpty("a Spanish shout must fit its bubble and the bubble the table");
  }

  /// <summary>As the Settings row leaves it once Español is picked.</summary>
  private static readonly Dictionary<string, string> InSpanish = new() { ["hoss-settings"] = """{"language":"es"}""" };

  /// <summary>The lists a seat says (in a bubble by the seat); the rest burst out in the centre.</summary>
  private static readonly WordList[] SeatWords =
  [
    TrickWords.Winner, TrickWords.Loser, TrumpedWords.Winner, TrumpedWords.Victim, HossWords.Opponent,
    StuckDealerWords.Dealer, HandMadeWords.Bidder,
  ];

  private static object Staged(Shout shout) => new { text = shout.Text, words = shout.Words, emoji = shout.Emoji, spoken = shout.Spoken };

  /// <summary>Alice's table with Dave's live answer to Carol's Hoss on it, copied as the template for staged shouts.</summary>
  private static async Task StageAsync(HttpClient api, IPage page)
  {
    var (code, ids) = await DealtGameAsync(api);
    await OpenAsAliceAsync(page, code, ids);
    await PostAsync(api, $"/api/games/{code}/players/{ids[2]}/bids", new { bid = "Hoss" });
    await Assertions.Expect(page.Locator("[data-testid=reaction]")).ToBeVisibleAsync();
    await page.EvaluateAsync(StageShouts);
  }

  /// <summary>
  /// Copies a live shout into a template (its scoped CSS attribute included). <c>__shout(spot, mood, shout)</c> adds a
  /// still bubble at a seat spot (or a burst for 'centre'), built as ReactionBubble builds one: the words, a word joiner
  /// and the emoji in its own hidden span, or an emoji alone as a named picture. <c>__fits(spots, shouts)</c> draws
  /// each shout at each spot, one at a time, and returns the ones whose words run past the bubble or whose bubble
  /// (unrotated) leaves the shouts' layer.
  /// </summary>
  private const string StageShouts = """
    () => {
      const layer = document.querySelector('[data-testid=reactions]');
      const template = layer.querySelector('[data-testid=reaction]').cloneNode(true);
      template.querySelector('.sr')?.remove();
      template.removeAttribute('data-id');
      const scope = [...template.attributes].find(a => a.name.startsWith('b-')).name;
      window.__hideLive = () => layer.querySelectorAll('[data-testid=reaction]:not([data-staged])').forEach(e => e.style.visibility = 'hidden');
      window.__shout = (spot, mood, shout) => {
        const bubble = template.cloneNode(true);
        const alone = shout.emoji && !shout.words;
        bubble.className = `reaction ${spot === 'centre' ? 'burst' : `seat ${spot}`} ${mood}${alone ? ' solo' : ''}`;
        bubble.dataset.spot = spot;
        bubble.dataset.staged = '';
        bubble.style.animation = 'none';
        const words = bubble.querySelector('.words');
        words.textContent = alone ? shout.emoji : shout.words;
        if (alone) {
          words.setAttribute('role', 'img');
          words.setAttribute('aria-label', shout.spoken);
        } else if (shout.emoji) {
          const emoji = document.createElement('span');
          emoji.setAttribute(scope, '');
          emoji.className = 'emoji';
          emoji.setAttribute('aria-hidden', 'true');
          emoji.textContent = shout.emoji;
          words.append('\u2060', emoji);
        }
        layer.appendChild(bubble);
        return bubble;
      };
      window.__fits = async (spots, shouts) => {
        const misses = [];
        const table = layer.getBoundingClientRect();
        for (const spot of spots)
          for (const shout of shouts) {
            const bubble = window.__shout(spot, 'cheer', shout);
            await null;   // hoss-card-motion.js places it by its seat's badge as it comes in
            bubble.style.transform = 'var(--shift)';
            // The words past the bubble's edge, as scrollWidth would say, but not counting its tail, drawn outside it.
            const style = getComputedStyle(bubble);
            const past = Math.round(parseFloat(style.paddingLeft) + bubble.querySelector('.words').offsetWidth - bubble.clientWidth);
            const box = bubble.getBoundingClientRect();
            const out = Math.max(table.left - box.left, box.right - table.right, 0);
            if (past > 0 || out > 0.5)
              misses.push(`${spot} "${shout.text}": ${past}px past its bubble, ${Math.round(out)}px off the table`);
            bubble.remove();
          }
        return misses;
      };
    }
    """;

  private static async Task OpenAsAliceAsync(IPage page, string code, IReadOnlyDictionary<int, int> ids)
  {
    await SeatBook.RememberIn(page, $"/games/{code}/play?playerId={ids[0]}");
    await page.GotoAsync($"/games/{code}/play?playerId={ids[0]}");
    await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Bidding");
  }

  /// <summary>A new game, four players seated and ready, the first hand dealt by Bob (seat 1); returns seat → player id.</summary>
  private static async Task<(string Code, IReadOnlyDictionary<int, int> Ids)> DealtGameAsync(HttpClient api)
  {
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();

    var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[game.Dealer!.Value] });
    return (code, ids);
  }

  /// <summary>
  /// North-South bids one (the others pass), spades are trump, and everyone plays the first card the server takes,
  /// until one card is left; returns the player who holds it.
  /// </summary>
  private static async Task<int> PlayAllButTheLastCardAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids)
  {
    for (var step = 0; step < 100; step++)
    {
      var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
      var seat = game.CurrentSeat ?? -1;
      switch (game.Stage)
      {
        case GameStage.Bidding:
          var ours = new Seat(seat).Team == Team.NorthSouth && game.Bids.All(b => new Seat(b.Seat).Team != Team.NorthSouth || b.Bid == Bid.Pass);
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = ours ? "One" : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = "Spades" });
          break;
        case GameStage.Playing when game.Players.Sum(p => p.Cards) == 1:
          return ids[seat];
        case GameStage.Playing:
          await PlayAnyCardAsync(api, code, ids[seat]);
          break;
        default:
          throw new InvalidOperationException($"Unexpected stage {game.Stage}.");
      }
    }

    throw new InvalidOperationException("The hand did not get to its last card.");
  }

  /// <summary>
  /// <paramref name="lone"/> (Alice, seat 0, unless said) goes Hoss with <paramref name="trump"/> and takes no partner
  /// card; then everyone plays the first card the server takes until the hand ends (at the first trick the lone player
  /// loses, or after all six).
  /// </summary>
  private static async Task PlayAHossHandAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids, int lone = 0,
    string trump = "Spades")
  {
    // Bob (seat 1) deals and Carol bids first. Both opponents of the Hoss pass on it, clockwise from the lone player (rule 5).
    foreach (var seat in new[] { 2, 3, 0, 1 }.TakeWhile(s => s != lone))
      await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = "Pass" });
    await PostAsync(api, $"/api/games/{code}/players/{ids[lone]}/bids", new { bid = "Hoss" });
    foreach (var opponent in new[] { (lone + 1) % 4, (lone + 3) % 4 })
      await PostAsync(api, $"/api/games/{code}/players/{ids[opponent]}/bids", new { bid = "Pass" });

    await PostAsync(api, $"/api/games/{code}/players/{ids[lone]}/trump", new { suit = trump });
    await PostAsync(api, $"/api/games/{code}/players/{ids[lone]}/partner-card", new { request = "Skip" });

    for (var step = 0; step < 30; step++)
    {
      var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
      if (game.Stage != GameStage.Playing)
        return;
      await PlayAnyCardAsync(api, code, ids[game.CurrentSeat!.Value]);
    }

    throw new InvalidOperationException("The Hoss hand did not end.");
  }

  /// <summary>Carol (seat 2) bids one for North-South, the others pass, and she names <paramref name="trump"/>.</summary>
  private static async Task BidOneAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids, string trump)
  {
    foreach (var seat in new[] { 2, 3, 0, 1 })
      await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = seat == 2 ? "One" : "Pass" });
    await PostAsync(api, $"/api/games/{code}/players/{ids[2]}/trump", new { suit = trump });
  }

  /// <summary>
  /// Plays the hand, each seat keeping its trumps while it can, until a seat with none of a suit led holds a trump before
  /// the trick's last card: it plays that trump, and this returns.
  /// </summary>
  private static async Task PlayUntilATrumpOnASuitLedAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids)
  {
    for (var step = 0; step < 30; step++)
    {
      var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
      if (game is not { Stage: GameStage.Playing, CurrentSeat: { } seat, Trump: { } trump })
        break;

      var id = ids[seat];
      var hand = (await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={id}"))).Hand;
      var led = game.CurrentTrick is { Plays: [var first, ..] } ? Trumps.EffectiveSuit(first.Card, trump) : (Suit?)null;
      var trumps = hand.Where(c => Trumps.IsTrump(c, trump)).ToList();
      // Not with the trick's last card: one that takes an ace or king that way says either this or the trumped cheer.
      var notLast = game.CurrentTrick!.Plays.Count < Seat.Count - 1;
      if (led is { } suit && suit != trump && notLast && hand.All(c => Trumps.EffectiveSuit(c, trump) != suit) && trumps.Count > 0)
      {
        await PostAsync(api, $"/api/games/{code}/players/{id}/cards", new { card = trumps[0] });
        return;
      }

      await PlayFirstAcceptedAsync(api, code, id, [.. hand.OrderBy(c => Trumps.IsTrump(c, trump))]);
    }

    throw new InvalidOperationException("Nobody trumped a suit they had none of.");
  }

  /// <summary>Plays the first card of the player's hand that the server accepts (a 400 changes nothing).</summary>
  private static async Task PlayAnyCardAsync(HttpClient api, string code, int playerId)
  {
    var mine = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={playerId}"));
    await PlayFirstAcceptedAsync(api, code, playerId, mine.Hand);
  }

  /// <summary>Plays the first of <paramref name="cards"/> that the server accepts (a 400 changes nothing).</summary>
  private static async Task PlayFirstAcceptedAsync(HttpClient api, string code, int playerId, IEnumerable<Card> cards)
  {
    foreach (var card in cards)
    {
      using var response = await api.PostAsJsonAsync($"/api/games/{code}/players/{playerId}/cards", new { card });
      if (response.IsSuccessStatusCode)
        return;
      response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    throw new InvalidOperationException($"No card of player {playerId} could be played.");
  }

  private static async Task<string> CreateGameAsync(HttpClient api)
  {
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await api.PostAsync("/api/games", null);
      if (response.StatusCode != HttpStatusCode.Conflict)
        return (await ReadAsync<CreateGameResponse>(response)).GameId.ToString();
    }

    throw new InvalidOperationException("Couldn't create a game.");
  }

  private static async Task PostAsync(HttpClient api, string path, object body)
  {
    using var response = await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
  }

  private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
  {
    using (response)
    {
      response.EnsureSuccessStatusCode();
      return (await response.Content.ReadFromJsonAsync<T>())!;
    }
  }
}
