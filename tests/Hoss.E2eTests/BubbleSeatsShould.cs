using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;

namespace Hoss.E2eTests;

/// <summary>
/// Whose bubble is whose: mid-trick, every seat at Alice's table says a quick reaction at once (Bob on her left, Carol
/// across, Dave on her right, and Alice herself). Each bubble must come from its own seat: on that seat's side of the
/// felt, beside its badge, its tail pointing at the badge; and it keeps off the cards on the felt (a small overlap at
/// the edge at most) and off the controls. Checked in both themes at the three viewports, with the cards played from
/// the top and right (Carol leads) and from the right and left (Dave leads).
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class BubbleSeatsShould(HossAppFixture app)
{
  [Theory]
  [InlineData("wood", 2)]
  [InlineData("neon", 2)]
  [InlineData("wood", 3)]
  [InlineData("neon", 3)]
  public async Task ShowEachBubbleByItsOwnSeat(string theme, int leader)
  {
    using var flags = app.WithFlags(HossFeatures.QuickReactions);
    using var api = app.Api();
    var misses = new List<string>();

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"43-bubble-seats-{(leader == 2 ? "top" : "sides")}-{theme}", "/", async page =>
    {
      var (code, ids) = await DealtGameAsync(api);
      await BidOneAndPlayAsync(api, code, ids, leader);
      await SeatBook.RememberIn(page, $"/games/{code}/play?playerId={ids[0]}");
      await page.GotoAsync($"/games/{code}/play?playerId={ids[0]}");
      await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Playing");
      await Assertions.Expect(page.Locator("[data-testid=trick-area] .playing-card")).ToHaveCountAsync(leader == 2 ? 2 : 3);

      var others = new List<IBrowserContext>();
      try
      {
        var pages = new List<(IPage Page, string Reaction)>();
        foreach (var (seat, reaction) in new[] { (1, "nice"), (2, "eyes"), (3, "sorry-partner") })
        {
          var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
          others.Add(context);
          var other = await context.NewPageAsync();
          await SeatBook.RememberIn(other, $"/games/{code}/play?playerId={ids[seat]}");
          await other.GotoAsync($"/games/{code}/play?playerId={ids[seat]}");
          await Assertions.Expect(other.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Playing");
          await other.Locator("[data-testid=my-badge]").ClickAsync();
          pages.Add((other, reaction));
        }

        await page.Locator("[data-testid=my-badge]").ClickAsync();
        await Task.WhenAll(pages.Select(p => p.Page.Locator($"[data-testid=quick-{p.Reaction}]").ClickAsync())
          .Append(page.Locator("[data-testid=quick-well-played]").ClickAsync()));

        await Assertions.Expect(page.Locator("[data-testid=reaction][data-kind=Quick]")).ToHaveCountAsync(4);
        await page.EvaluateAsync("() => Promise.all(document.querySelectorAll('[data-testid=reaction]').values().flatMap(b => b.getAnimations()).map(a => a.finished))");
        var size = page.ViewportSize!;
        foreach (var miss in await page.EvaluateAsync<string[]>(Misplaced))
          misses.Add($"{theme} {size.Width}x{size.Height}: {miss}");
      }
      finally
      {
        foreach (var context in others)
          await context.DisposeAsync();
      }
    }, theme);

    string.Join(Environment.NewLine, misses).Should().BeEmpty("every bubble comes from its own seat and keeps off the cards and controls");
  }

  /// <summary>
  /// What is wrong with each seat's bubble, measured unrotated: which side of the felt it is on, whether it sits by its
  /// badge, which way its tail points, and what it covers (a card on the felt by more than a small edge, a control).
  /// </summary>
  private const string Misplaced = """
    () => {
      const rect = e => e.getBoundingClientRect();
      const centre = r => ({ x: r.left + r.width / 2, y: r.top + r.height / 2 });
      const overlap = (a, b) => Math.max(0, Math.min(a.right, b.right) - Math.max(a.left, b.left)) * Math.max(0, Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top));
      const felt = rect(document.querySelector('[data-testid=table]'));
      const middle = centre(felt);
      const badges = {
        left: document.querySelector('[data-testid=table-seat-left] [data-testid^=seat-badge]'),
        right: document.querySelector('[data-testid=table-seat-right] [data-testid^=seat-badge]'),
        top: document.querySelector('[data-testid=table-seat-top] [data-testid^=seat-badge]'),
        bottom: document.querySelector('[data-testid=my-badge]'),
      };
      const misses = [], placed = [];
      for (const bubble of document.querySelectorAll('[data-testid=reaction][data-kind=Quick]')) {
        const spot = bubble.dataset.spot;
        bubble.style.transform = 'var(--shift)';
        const b = rect(bubble), c = centre(b);
        const badge = rect(badges[spot]);
        const say = what => misses.push(`${spot} bubble (${Math.round(b.left)},${Math.round(b.top)} ${Math.round(b.width)}x${Math.round(b.height)}) ${what}`);

        const side = { left: c.x < middle.x - felt.width * .1, right: c.x > middle.x + felt.width * .1, top: c.y < middle.y, bottom: c.y > middle.y }[spot];
        if (!side) say(`is not on the ${spot} side of the felt (centre ${Math.round(middle.x)},${Math.round(middle.y)})`);
        const apart = Math.max(badge.left - b.right, b.left - badge.right, badge.top - b.bottom, b.top - badge.bottom);
        if (apart > 24) say(`is ${Math.round(apart)}px from its seat's badge`);

        // The tail's tip (its box drawn unrotated, 12px square) must point at the badge: the badge lies the way it
        // points, and the tip is across from the badge, give or take a little.
        const tail = getComputedStyle(bubble, '::after');
        const px = v => parseFloat(v);
        const tailAt = px(tail.top) < 0 ? 'up' : px(tail.bottom) < 0 ? 'down' : px(tail.left) < 0 ? 'left' : px(tail.right) < 0 ? 'right' : 'none';
        const tip = { x: b.left + px(tail.left) + 6, y: b.top + px(tail.top) + 6 };
        const across = (tailAt === 'up' || tailAt === 'down')
          ? tip.x >= badge.left - 12 && tip.x <= badge.right + 12
          : tip.y >= badge.top - 12 && tip.y <= badge.bottom + 12;
        const ahead = { up: badge.bottom <= tip.y + 6, down: badge.top >= tip.y - 6, left: badge.right <= tip.x + 6, right: badge.left >= tip.x - 6 }[tailAt] ?? false;
        if (!across || !ahead)
          say(`has its tail pointing ${tailAt} from ${Math.round(tip.x)},${Math.round(tip.y)}, not at its seat's badge (${Math.round(badge.left)},${Math.round(badge.top)} ${Math.round(badge.width)}x${Math.round(badge.height)})`);
        if (overlap(b, badge) > 0) say('covers its own badge');

        for (const card of document.querySelectorAll('[data-testid=trick-area] .playing-card')) {
          const r = rect(card);
          if (r.width < 1) continue;
          const share = overlap(b, r) / (r.width * r.height);
          if (share > .12) say(`covers ${Math.round(share * 100)}% of ${card.getAttribute('aria-label') ?? 'a card'} on the felt`);
        }
        for (const control of document.querySelectorAll('[data-testid=status], [data-testid=hand] .playing-card, .actions button, [data-testid=corner-bar]')) {
          const r = rect(control);
          if (r.width > 1 && overlap(b, r) > 4)
            say(`covers ${control.dataset.testid ?? control.getAttribute('aria-label') ?? control.textContent.trim()}`);
        }
        // The trump mark pressed into the felt: no more than its edge.
        const mark = document.querySelector('[data-testid=trump-mark] svg');
        if (mark) {
          const r = rect(mark);
          if (r.width > 1 && overlap(b, r) / (r.width * r.height) > .1) say('covers the trump mark');
        }
        for (const other of placed)
          if (overlap(b, other.box) > 0) say(`overlaps the ${other.spot} bubble`);
        placed.push({ spot, box: b });
        bubble.style.transform = '';
      }
      return misses;
    }
    """;

  /// <summary>
  /// Bidding goes round from Carol (seat 2): <paramref name="leader"/> bids one, the others pass, names spades and leads;
  /// the next seat follows, and with Dave leading Alice (the viewer) plays too, so Bob is the one left to play.
  /// </summary>
  private static async Task BidOneAndPlayAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids, int leader)
  {
    foreach (var seat in new[] { 2, 3, 0, 1 })
      await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = seat == leader ? "One" : "Pass" });
    await PostAsync(api, $"/api/games/{code}/players/{ids[leader]}/trump", new { suit = "Spades" });

    var plays = leader == 2 ? 2 : 3;
    for (var played = 0; played < plays; played++)
    {
      var game = await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));
      await PlayAnyCardAsync(api, code, ids[game.CurrentSeat!.Value]);
    }
  }

  private static async Task PlayAnyCardAsync(HttpClient api, string code, int playerId)
  {
    var hand = (await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={playerId}"))).Hand;
    foreach (var card in hand)
    {
      using var response = await api.PostAsJsonAsync($"/api/games/{code}/players/{playerId}/cards", new { card });
      if (response.IsSuccessStatusCode)
        return;
    }

    throw new InvalidOperationException("No card in the hand could be played.");
  }

  /// <summary>A new game, four players seated and ready, the first hand dealt by Bob (seat 1); returns seat → player id.</summary>
  private static async Task<(string Code, IReadOnlyDictionary<int, int> Ids)> DealtGameAsync(HttpClient api)
  {
    var code = (await ReadAsync<CreateGameResponse>(await api.PostAsync("/api/games", null))).GameId.ToString();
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
