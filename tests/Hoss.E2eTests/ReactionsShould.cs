using System.Net;
using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;
using Hoss.Ui.Table;

namespace Hoss.E2eTests;

/// <summary>
/// The table's shouts in a real browser. Four players sit down through the API and Bob (seat 1) deals; Alice
/// (seat 0) watches. Her partner Carol goes Hoss: Dave, on Alice's right, answers it in a bubble by his seat.
/// Bob, the dealer, overcalls with a Double Hoss: the table bursts out in the centre. Frames in both themes at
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

      await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync();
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

      await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync();
      var burst = page.Locator("[data-testid=reaction][data-spot=centre]");
      await Assertions.Expect(burst).ToBeVisibleAsync();

      var shout = (await burst.BoundingBoxAsync())!;
      var badge = (await page.Locator("[data-testid=seat-badge-2]").BoundingBoxAsync())!;
      var overlaps = shout.X < badge.X + badge.Width && badge.X < shout.X + shout.Width
        && shout.Y < badge.Y + badge.Height && badge.Y < shout.Y + shout.Height;
      overlaps.Should().BeFalse($"the burst ({shout.X},{shout.Y} {shout.Width}x{shout.Height}) must not cover the top seat's badge ({badge.X},{badge.Y} {badge.Width}x{badge.Height})");
    });
  }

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
      window.__fits = (spots, shouts) => {
        const misses = [];
        const table = layer.getBoundingClientRect();
        for (const spot of spots)
          for (const shout of shouts) {
            const bubble = window.__shout(spot, 'cheer', shout);
            bubble.style.transform = 'var(--shift)';
            const past = bubble.scrollWidth - bubble.clientWidth;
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
  /// Alice (seat 0) goes Hoss with spades and takes no partner card; then everyone plays the first card the server
  /// takes until the hand ends (at the first trick Alice loses, or after all six).
  /// </summary>
  private static async Task PlayAHossHandAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids)
  {
    foreach (var (seat, bid) in new[] { (2, "Pass"), (3, "Pass"), (0, "Hoss"), (1, "Pass") })
      await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid });
    await PostAsync(api, $"/api/games/{code}/players/{ids[0]}/trump", new { suit = "Spades" });
    await PostAsync(api, $"/api/games/{code}/players/{ids[0]}/partner-card", new { request = "Skip" });

    for (var step = 0; step < 30; step++)
    {
      var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
      if (game.Stage != GameStage.Playing)
        return;
      await PlayAnyCardAsync(api, code, ids[game.CurrentSeat!.Value]);
    }

    throw new InvalidOperationException("The Hoss hand did not end.");
  }

  /// <summary>Plays the first card of the player's hand that the server accepts (a 400 changes nothing).</summary>
  private static async Task PlayAnyCardAsync(HttpClient api, string code, int playerId)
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
