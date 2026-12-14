using System.Net;
using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;

namespace Hoss.E2eTests;

/// <summary>
/// The special celebrations (docs/sound-and-haptics.md#celebrations) on the real table. Four players play through the API
/// (each hand the team behind bids one, the other passes, spades are trump, each player plays the first card the server
/// accepts; the E2E deck is seeded, so the game is the same every run) while Alice (North-South, wooden table, a phone)
/// and Bob (East-West, neon, a desktop) watch every hand from its deal. The lead swinging to a team is a big win for it:
/// that player's felt plays a celebration first, clipped to the felt, and the hand summary opens after it. The winners'
/// screen plays one of the game's three. Nothing scrolls meanwhile. Which celebration is the hand's seed's pick
/// (Table/Celebrations, pinned by the bUnit CelebrationsShould); the drawing itself is wwwroot/hoss-celebrate.js.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class CelebrationsShould(HossAppFixture app)
{
  private static readonly string[] BigWins = ["stamp", "burst", "fountain", "fireworks", "shine", "crown"];
  private static readonly string[] GameWins = ["trophy", "fan", "finale"];

  // Every celebration layer the page adds, with whether the hand summary was open then, and its box against the felt's.
  private const string Watch = """
    window.__celebrations = [];
    new MutationObserver(() => {
      for (const layer of document.querySelectorAll('[data-celebration]:not([data-seen])')) {
        layer.dataset.seen = '1';
        const r = layer.getBoundingClientRect();
        const felt = layer.closest('[data-testid=table]')?.getBoundingClientRect();
        window.__celebrations.push({
          name: layer.dataset.celebration,
          summary: !!document.querySelector('[data-testid=hand-summary]'),
          inside: !felt || (r.left >= felt.left - 1 && r.top >= felt.top - 1 && r.right <= felt.right + 1 && r.bottom <= felt.bottom + 1),
          clipped: getComputedStyle(layer).overflow === 'hidden',
          scrolls: document.documentElement.scrollHeight > innerHeight || document.documentElement.scrollWidth > innerWidth,
        });
      }
    }).observe(document, { childList: true, subtree: true });
    """;

  private sealed class Seen
  {
    public string Name { get; init; } = "";
    public bool Summary { get; init; }
    public bool Inside { get; init; }
    public bool Clipped { get; init; }
    public bool Scrolls { get; init; }
  }

  private sealed record Viewer(string Name, Team Team, string Theme, int Width, int Height);

  private static readonly Viewer[] Viewers =
  [
    new("alice", Team.NorthSouth, "wood", 390, 844),
    new("bob", Team.EastWest, "neon", 1280, 800),
  ];

  // The game, hand by hand (the dealer goes round from seat 1): who bids and what. With the seeded deck North-South
  // take 4, 1, 4, 1 tricks under dealers 1, 2, 3, 0 and East-West 1, 4, 1, 4, so the lead swings at hand 3 (to
  // North-South: 0-1, -2-1, 2-1), hand 4 (to East-West: 2-5) and hand 5 (back: 6-5), and North-South reach 31 at hand 15.
  private static readonly (Team Bidder, string Bid, bool Watched)[] Plan =
  [
    (Team.EastWest, "One", false),
    (Team.NorthSouth, "Two", false),   // set: -2
    (Team.NorthSouth, "One", true),
    (Team.EastWest, "One", true),
    (Team.NorthSouth, "One", true),
    .. Enumerable.Repeat((Team.NorthSouth, "One", false), 9),
    (Team.NorthSouth, "One", true),    // 27 + 4: the game
  ];

  [Fact]
  public async Task PlayABigWinOnTheFeltBeforeTheSummaryAndTheGameOnTheWinnersScreen()
  {
    using var api = app.Api();
    var code = await CreateGameAsync(api);
    var ids = new Dictionary<int, int>();   // seat → player id
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync<JoinGameResponse>(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      ids[joined.Seat] = joined.PlayerId;
    }

    foreach (var id in ids.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", null)).EnsureSuccessStatusCode();

    var seen = new List<(int Hand, Viewer Viewer, Seen Celebration)>();
    for (var hand = 1; hand <= Plan.Length; hand++)
    {
      var (bidder, bid, watched) = Plan[hand - 1];
      var dealt = await GameAsync(api, code);
      dealt.Stage.Should().Be(GameStage.ReadyToDeal, "hand {0} of the plan is still to play", hand);
      await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[dealt.Dealer!.Value] });

      var pages = new List<(Viewer Viewer, IPage Page)>();
      if (watched)
        foreach (var viewer in Viewers)
          pages.Add((viewer, await OpenAsync(code, ids[viewer.Team == Team.NorthSouth ? 0 : 1], viewer)));

      await PlayHandAsync(api, code, ids, bidder, bid);

      var after = await GameAsync(api, code);
      foreach (var (viewer, page) in pages)
      {
        if (after.Stage == GameStage.Finished)
          await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToBeVisibleAsync(new() { Timeout = 15_000 });
        else
          await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync(new() { Timeout = 15_000 });
        (await page.EvaluateAsync<bool>("() => document.documentElement.scrollHeight > innerHeight || document.documentElement.scrollWidth > innerWidth"))
          .Should().BeFalse("hand {0} fits {1}'s screen", hand, viewer.Name);
        var layers = await page.EvaluateAsync<Seen[]>("() => window.__celebrations");
        seen.AddRange(layers.Select(c => (hand, viewer, c)));
        await page.Context.CloseAsync();
      }
    }

    (await GameAsync(api, code)).Winner.Should().Be(Team.NorthSouth);
    seen.Select(s => (s.Hand, s.Viewer.Name)).Should().Equal(
      [(3, "alice"), (4, "bob"), (5, "alice"), (15, "alice")],
      "the team the lead swings to celebrates and the other doesn't, and so do the game's winners");
    seen.Take(3).Should().AllSatisfy(s =>
    {
      s.Celebration.Name.Should().BeOneOf(BigWins);
      s.Celebration.Summary.Should().BeFalse("the celebration plays first, the summary after it");
      s.Celebration.Inside.Should().BeTrue("a big win's celebration stays on the felt");
      s.Celebration.Clipped.Should().BeTrue("nothing of it leaves the felt");
      s.Celebration.Scrolls.Should().BeFalse("a celebration never makes the table scroll");
    });
    seen[^1].Celebration.Name.Should().BeOneOf(GameWins);
    seen[^1].Celebration.Clipped.Should().BeTrue("the game's celebration stays on the won screen's hero");
    seen[^1].Celebration.Scrolls.Should().BeFalse("the won screen never scrolls");
  }

  private async Task<IPage> OpenAsync(string code, int playerId, Viewer viewer)
  {
    var path = $"/games/{code}/play?playerId={playerId}";
    var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = viewer.Width, Height = viewer.Height },
    });
    await SeatBook.RememberIn(context, path);
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{viewer.Theme}');");
    await context.AddInitScriptAsync(Watch);
    var page = await context.NewPageAsync();
    await page.GotoAsync(path);
    await Assertions.Expect(page.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Bidding");
    return page;
  }

  /// <summary>Bids (the <paramref name="bidder"/> team's first seat <paramref name="bid"/>, everyone else passes), names trump and plays the hand through the API.</summary>
  private static async Task PlayHandAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids, Team bidder, string bid)
  {
    for (var step = 0; step < 100; step++)
    {
      var game = await GameAsync(api, code);
      var seat = game.CurrentSeat ?? -1;
      switch (game.Stage)
      {
        case GameStage.Bidding:
          var ours = new Seat(seat).Team == bidder && game.Bids.All(b => new Seat(b.Seat).Team != bidder || b.Bid == Bid.Pass);
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = ours ? bid : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = "Spades" });
          break;
        case GameStage.Playing:
          await PlayAnyCardAsync(api, code, ids[seat]);
          break;
        default:
          return;   // scored: ReadyToDeal for the next dealer, or Finished
      }
    }

    throw new InvalidOperationException("The hand did not finish.");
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

  private static async Task<GameResponse> GameAsync(HttpClient api, string code) =>
    await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));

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
