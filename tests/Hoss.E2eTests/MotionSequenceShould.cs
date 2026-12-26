using System.Net.Http.Json;
using System.Text.Json;

namespace Hoss.E2eTests;

/// <summary>
/// The table's motion in a real browser, read from the animations the page actually starts (animationstart /
/// animationend, recorded in the page): a stage change plays in order (the bids are gathered to the winner before the
/// trump screen comes in), and a motion plays once per real change (the partner's card lands in the lone player's hand
/// once, not again each time her cards are drawn afresh). Ana (seat 0) calls Hoss over Ben's deal; Cy sits out.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class MotionSequenceShould(HossAppFixture app)
{
  // Every animationstart/animationend in the page, with its time; keyframe names carry the scoped-CSS suffix.
  private const string Recorder = """
    () => {
      window.hossAnimations = [];
      for (const type of ['animationstart', 'animationend'])
        document.addEventListener(type, e => window.hossAnimations.push({ type, name: e.animationName, at: performance.now() }), true);
    }
    """;

  [Fact]
  public async Task BringTheTrumpScreenInOnlyOnceTheBidsHaveGoneToTheWinner()
  {
    using var api = app.Api();
    var (code, ids) = await BiddingAsync(api, ("Cy", "Pass"), ("Dee", "Pass"), ("Ana", "Hoss"), ("Ben", "Pass"), ("Cy", "Pass"));
    var ana = await OpenAsync($"/games/{code}/play?playerId={ids["Ana"]}");
    await ana.EvaluateAsync(Recorder);

    await PostAsync(api, $"/api/games/{code}/players/{ids["Dee"]}/bids", new { bid = "Pass" });

    await ana.WaitForFunctionAsync("() => window.hossAnimations.some(a => a.type === 'animationstart' && a.name.startsWith('scene-in'))");
    await ana.WaitForFunctionAsync("() => window.hossAnimations.some(a => a.type === 'animationend' && a.name.startsWith('bid-collect'))");
    var sceneIn = await FirstAsync(ana, "animationstart", "scene-in");
    var gathered = await LastAsync(ana, "animationend", "bid-collect");

    sceneIn.Should().BeGreaterThanOrEqualTo(gathered - 50, "the trump screen comes in once the bids have gone to Ana, not on top of them");
  }

  [Fact]
  public async Task LandThePartnersCardInTheLonePlayersHandOnlyOnce()
  {
    using var api = app.Api();
    var (code, ids) = await BiddingAsync(api, ("Cy", "Pass"), ("Dee", "Pass"), ("Ana", "Hoss"), ("Ben", "Pass"), ("Cy", "Pass"), ("Dee", "Pass"));
    await PostAsync(api, $"/api/games/{code}/players/{ids["Ana"]}/trump", new { suit = "Spades" });
    var ana = await OpenAsync($"/games/{code}/play?playerId={ids["Ana"]}");
    var cy = await OpenAsync($"/games/{code}/play?playerId={ids["Cy"]}");

    // Trump is spades, so the ask is already "best spade" (#153): Ana only picks the card to give up.
    await Assertions.Expect(ana.Locator("[data-testid=swap-ask]")).ToContainTextAsync("ASK CY FOR THE BEST");
    await ana.Locator("[data-testid=hand] button[data-testid^=card-]").Last.ClickAsync();
    await ana.ClickAsync("[data-testid=swap]");
    await Assertions.Expect(cy.Locator("[data-testid=give]")).ToBeEnabledAsync();
    await ana.EvaluateAsync(Recorder);
    await cy.ClickAsync("[data-testid=give]");

    // The card lands and its FROM CY tag pops; then Ana leads another card, and her hand is drawn again.
    var received = ana.Locator("[data-testid=hand] [data-motion=received]");
    await Assertions.Expect(received).ToHaveCountAsync(1);
    var gift = (await received.GetAttributeAsync("data-testid"))!;
    await ana.WaitForFunctionAsync("() => window.hossAnimations.some(a => a.type === 'animationend' && a.name.startsWith('tag-pop'))");
    var lead = ana.Locator($"[data-testid=hand] button[data-testid^=card-]:not([data-testid={gift}])").First;
    await lead.ClickAsync();
    await ana.ClickAsync("[data-testid=play]");
    await Assertions.Expect(ana.Locator("[data-testid=hand] .playing-card")).ToHaveCountAsync(5);
    await Assertions.Expect(ana.Locator("[data-testid=status]")).ToContainTextAsync("Waiting for");

    (await CountAsync(ana, "animationstart", "card-receive")).Should().Be(1, "the partner's card lands once");
  }

  // Counts the felt's shakes: hoss-card-motion.js shakes it with element.animate when the right bar hits.
  private const string ShakeCounter = """
    window.hossFeltShakes = 0;
    const animate = Element.prototype.animate;
    Element.prototype.animate = function (...args) {
      if (this.matches('[data-testid=table]')) window.hossFeltShakes++;
      return animate.apply(this, args);
    };
    """;

  [Fact]
  public async Task SlamTheRightBarOnTheFeltAndShakeIt()
  {
    var (code, ids, holder, jack) = await RightBarReadyToLeadAsync();
    var viewer = await OpenAsync($"/games/{code}/play?playerId={ids[Watcher(holder)]}", ShakeCounter);
    await viewer.EvaluateAsync(Recorder);

    using var api = app.Api();
    await PostAsync(api, $"/api/games/{code}/players/{ids[holder]}/cards", new { card = jack });

    await viewer.WaitForFunctionAsync("() => window.hossAnimations.some(a => a.type === 'animationend' && a.name.startsWith('hoss-slam-ring'))");
    (await CountAsync(viewer, "animationstart", "hoss-card-slam")).Should().Be(1, "the right bar arrives with the slam");
    (await CountAsync(viewer, "animationstart", "hoss-slam-squash")).Should().Be(1, "and squashes on impact");
    (await viewer.EvaluateAsync<int>("() => window.hossFeltShakes")).Should().Be(1, "the felt shakes once as it hits");
    (await FirstAsync(viewer, "animationstart", "hoss-slam-ring")).Should().BeGreaterThan(await FirstAsync(viewer, "animationstart", "hoss-card-slam"));
  }

  [Fact]
  public async Task SlamTheRightBarWithoutMotionForAPlayerWhoAsksForLess()
  {
    var (code, ids, holder, jack) = await RightBarReadyToLeadAsync();
    var viewer = await OpenAsync($"/games/{code}/play?playerId={ids[Watcher(holder)]}", ShakeCounter, ReducedMotion.Reduce);
    await viewer.EvaluateAsync(Recorder);

    using var api = app.Api();
    await PostAsync(api, $"/api/games/{code}/players/{ids[holder]}/cards", new { card = jack });

    await viewer.WaitForFunctionAsync("() => window.hossAnimations.some(a => a.type === 'animationend' && a.name.startsWith('hoss-slam-glow'))");
    (await CountAsync(viewer, "animationstart", "hoss-card-slam")).Should().Be(0, "nothing travels or grows");
    (await CountAsync(viewer, "animationstart", "hoss-slam-squash")).Should().Be(0);
    (await viewer.EvaluateAsync<int>("() => window.hossFeltShakes")).Should().Be(0, "the felt stays still");
  }

  private static readonly string[] BiddingOrder = ["Cy", "Dee", "Ana", "Ben"];

  /// <summary>Someone who is not <paramref name="holder"/> watches the slam: the seat after them.</summary>
  private static string Watcher(string holder) => BiddingOrder[(Array.IndexOf(BiddingOrder, holder) + 1) % BiddingOrder.Length];

  /// <summary>
  /// Ben deals (the seeded deck: the same cards every run); the first bidder holding a jack wins the bid with Two, names
  /// that jack's suit, so it is the right bar, and is about to lead it.
  /// </summary>
  private async Task<(int Code, Dictionary<string, int> Ids, string Holder, string Jack)> RightBarReadyToLeadAsync()
  {
    using var api = app.Api();
    var (code, ids) = await BiddingAsync(api);
    var (holder, jack) = (await Task.WhenAll(BiddingOrder.Select(async name =>
      {
        var hand = (await api.GetFromJsonAsync<JsonElement>($"/api/games/{code}?playerId={ids[name]}")).GetProperty("hand");
        return (Name: name, Jack: hand.EnumerateArray().Select(c => c.GetString()!).FirstOrDefault(c => c.StartsWith('J')));
      })))
      .First(s => s.Jack is not null);

    foreach (var name in BiddingOrder)
      await PostAsync(api, $"/api/games/{code}/players/{ids[name]}/bids", new { bid = name == holder ? "Two" : "Pass" });
    var suit = jack![^1] switch { 'S' => "Spades", 'H' => "Hearts", 'D' => "Diamonds", _ => "Clubs" };
    await PostAsync(api, $"/api/games/{code}/players/{ids[holder]}/trump", new { suit });
    return (code, ids, holder, jack);
  }

  private static Task<double> FirstAsync(IPage page, string type, string name) =>
    page.EvaluateAsync<double>($"() => window.hossAnimations.find(a => a.type === '{type}' && a.name.startsWith('{name}')).at");

  private static Task<double> LastAsync(IPage page, string type, string name) =>
    page.EvaluateAsync<double>($"() => window.hossAnimations.filter(a => a.type === '{type}' && a.name.startsWith('{name}')).at(-1).at");

  private static Task<int> CountAsync(IPage page, string type, string name) =>
    page.EvaluateAsync<int>($"() => window.hossAnimations.filter(a => a.type === '{type}' && a.name.startsWith('{name}')).length");

  private async Task<IPage> OpenAsync(string path, string? init = null, ReducedMotion motion = ReducedMotion.NoPreference)
  {
    var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl, ViewportSize = new() { Width = 390, Height = 844 }, ReducedMotion = motion,
    });
    await SeatBook.RememberIn(context, path);
    if (init is not null)
      await context.AddInitScriptAsync(init);
    var page = await context.NewPageAsync();
    await page.GotoAsync(path);
    await page.Locator("[data-testid=status]").WaitForAsync();
    return page;
  }

  /// <summary>Four players sit down and ready up, Ben (seat 1) deals, and the given bids are placed in order.</summary>
  private static async Task<(int Code, Dictionary<string, int> Ids)> BiddingAsync(HttpClient api, params (string Name, string Bid)[] bids)
  {
    var code = await NewGame.CreateAsync(api);

    var ids = new Dictionary<string, int>();
    foreach (var (name, team) in new[] { ("Ana", "NorthSouth"), ("Ben", "EastWest"), ("Cy", "NorthSouth"), ("Dee", "EastWest") })
      ids[name] = (await PostAsync(api, $"/api/games/{code}/players", new { name, team })).GetProperty("playerId").GetInt32();
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);

    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids["Ben"] });
    foreach (var (name, bid) in bids)
      await PostAsync(api, $"/api/games/{code}/players/{ids[name]}/bids", new { bid });

    return (code, ids);
  }

  private static async Task<JsonElement> PostAsync(HttpClient api, string path, object? body)
  {
    using var response = body is null ? await api.PostAsync(path, null) : await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }
}
