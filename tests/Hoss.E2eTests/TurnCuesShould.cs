using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;

namespace Hoss.E2eTests;

/// <summary>
/// The turn cues in a real browser, in both themes at every viewport: the banner on your bid, the waiting line
/// while another player bids, and in trick play the card winning so far, with Guided mode's "partner has it"
/// hint when your partner holds the trick. The game is driven through the API; each frame fails if it scrolls.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class TurnCuesShould(HossAppFixture app)
{
  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task SayItIsYourBidAndWhoElseIsBidding(string theme)
  {
    using var api = app.Api();
    var table = await DealtAsync(api);
    var bidder = table.BySeat[(table.Dealer + 1) % 4];
    var other = table.BySeat[(table.Dealer + 2) % 4];

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"24-turn-your-bid-{theme}", table.Path(bidder), async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
      await Assertions.Expect(page.Locator("[data-testid=bid-pad]")).ToBeVisibleAsync();
    }, theme);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"25-turn-waiting-bid-{theme}", table.Path(other), async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync($"Waiting for {table.Names[bidder]} to bid");
      await Assertions.Expect(page.Locator(".seat-badge.turn")).ToHaveCountAsync(1);
    }, theme);
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task SwitchVibrationOffInTheSettingsSheet(string theme)
  {
    using var api = app.Api();
    var table = await DealtAsync(api);
    var bidder = table.BySeat[(table.Dealer + 1) % 4];

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"28-turn-vibration-off-{theme}", table.Path(bidder), async page =>
    {
      await page.ClickAsync("[data-testid=settings-button]");
      await page.ClickAsync("[data-testid=switch-vibration]");
      await Assertions.Expect(page.Locator("[data-testid=switch-vibration]")).ToHaveAttributeAsync("aria-checked", "false");
      await Assertions.Expect(page.Locator("[data-testid=switch-sound]")).ToHaveAttributeAsync("aria-checked", "true");
    }, theme);
  }

  // Counts what the page does with Web Audio: AudioContexts made (and the audio session's type at that moment) and
  // sources started. With `session`, the page has navigator.audioSession (Safari 17+, iOS); without, it has none (as
  // Chromium, Firefox and older Safari).
  private static string AudioSpy(bool session) => $$"""
    window.__audio = { made: 0, started: 0, typeAtMake: null, types: [] };
    {
      const audioSession = { value: 'auto', get type() { return this.value; }, set type(v) { this.value = v; window.__audio.types.push(v); } };
      Object.defineProperty(Navigator.prototype, 'audioSession', { configurable: true, get: () => {{(session ? "audioSession" : "undefined")}} });
      const Base = window.AudioContext;
      window.AudioContext = class extends Base {
        constructor(...args) {
          super(...args);
          window.__audio.made++;
          window.__audio.typeAtMake = navigator.audioSession?.type ?? null;
          window.__audio.context = this;
        }
      };
      const start = AudioScheduledSourceNode.prototype.start;
      AudioScheduledSourceNode.prototype.start = function (...args) { window.__audio.started++; return start.apply(this, args); };
    }
    """;

  private static List<string> WatchErrors(IPage page)
  {
    var errors = new List<string>();
    page.Console += (_, message) =>
    {
      if (message.Type is "error" or "warning" && message.Text.Contains("audio", StringComparison.OrdinalIgnoreCase))
        errors.Add(message.Text);
    };
    page.PageError += (_, error) => errors.Add(error);
    return errors;
  }

  [Fact]
  public async Task PlayTheSoundsByDefaultAfterThePlayersFirstTap()
  {
    using var api = app.Api();
    var table = await DealtAsync(api);
    var bidder = table.BySeat[(table.Dealer + 1) % 4];
    var next = table.BySeat[(table.Dealer + 2) % 4];

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "29-turn-sound-on", table.Path(next), async page =>
    {
      await page.AddInitScriptAsync(AudioSpy(session: false));
      await page.ReloadAsync();
      var errors = WatchErrors(page);

      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync($"Waiting for {table.Names[bidder]} to bid");
      await page.ClickAsync("[data-testid=settings-button]");
      await Assertions.Expect(page.Locator("[data-testid=switch-sound]")).ToHaveAttributeAsync("aria-checked", "true");
      await page.ClickAsync("[data-testid=close-settings]");
      (await page.EvaluateAsync<int>("() => window.__audio.made")).Should().Be(1, "the player's first tap starts the audio, as sound is on");

      // The bid lands with a tok and it is this player's move: both sound, with nothing switched on first.
      (await api.PostAsJsonAsync($"/api/games/{table.Code}/players/{bidder}/bids", new { bid = "One" })).EnsureSuccessStatusCode();
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
      await page.WaitForFunctionAsync("() => window.__audio.started > 0 && window.__audio.context.state === 'running'");

      errors.Should().BeEmpty("the sounds are best effort and never throw or warn");
    }, viewports: [Screens.Viewports[0]]);
  }

  [Fact]
  public async Task RememberSoundOffAfterAReload()
  {
    using var api = app.Api();
    var table = await DealtAsync(api);
    var bidder = table.BySeat[(table.Dealer + 1) % 4];

    await Screens.CaptureAtAsync(app.Browser, app.BaseUrl, "29-sound-remembered", table.Path(bidder), async page =>
    {
      await page.ClickAsync("[data-testid=settings-button]");
      await page.ClickAsync("[data-testid=switch-sound]");
      await Assertions.Expect(page.Locator("[data-testid=switch-sound]")).ToHaveAttributeAsync("aria-checked", "false");
      await page.WaitForFunctionAsync("() => localStorage.getItem('hoss-settings') === '{\"sound\":false,\"vibration\":true,\"music\":false}'");

      await page.ReloadAsync();
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("YOUR BID");
      await page.ClickAsync("[data-testid=settings-button]");
      await Assertions.Expect(page.Locator("[data-testid=switch-sound]")).ToHaveAttributeAsync("aria-checked", "false");
      await Assertions.Expect(page.Locator("[data-testid=switch-vibration]")).ToHaveAttributeAsync("aria-checked", "true");
    }, viewports: [Screens.Viewports[0]]);
  }

  // (Playwright's evaluate counts as a user gesture in Chromium, so "nothing before the first tap" is left to the module's
  // own userActivation check; these check the session type and that the sound plays without an error.)
  [Fact]
  public async Task SetAnAmbientAudioSessionSoTheSilentSwitchMutesTheSounds()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync(AudioSpy(session: true));
    var page = await context.NewPageAsync();
    var errors = WatchErrors(page);
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();

    await page.EvaluateAsync("async () => { window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js'); __fx.want(true); }");

    await page.Mouse.ClickAsync(2, 2);
    await page.EvaluateAsync("() => __fx.sound('turn', 'wood')");

    (await page.EvaluateAsync<string>("() => navigator.audioSession.type")).Should().Be("ambient");
    (await page.EvaluateAsync<string?>("() => window.__audio.typeAtMake")).Should().Be("ambient", "the session is ambient before the AudioContext is made");
    await page.WaitForFunctionAsync("() => window.__audio.started > 0");
    errors.Should().BeEmpty();
  }

  [Fact]
  public async Task PlayTheFirstSoundAfterATapWhereThereIsNoAudioSession()
  {
    await using var context = await app.Browser.NewContextAsync(new() { BaseURL = app.BaseUrl });
    await context.AddInitScriptAsync(AudioSpy(session: false));
    var page = await context.NewPageAsync();
    var errors = WatchErrors(page);
    await page.GotoAsync("/");
    await page.Locator("[data-testid=play-friends]").WaitForAsync();

    await page.EvaluateAsync("async () => { window.__fx = await import('./_content/Hoss.Ui/hoss-feedback.js'); __fx.want(true); }");

    await page.Mouse.ClickAsync(2, 2);
    await page.EvaluateAsync("() => __fx.sound('turn', 'wood')");

    await page.WaitForFunctionAsync("() => window.__audio.started > 0 && window.__audio.context.state === 'running'");
    errors.Should().BeEmpty("no audio session is no error");
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task HintTheCardsThatWouldBeatYourPartnerInGuidedMode(string theme)
  {
    using var api = app.Api();
    var (table, viewer, hinted) = await PlayUntilAsync(api, partnerWinning: true);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"26-turn-partner-winning-guided-{theme}", table.Path(viewer), async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
      await page.ClickAsync("[data-testid=settings-button]");
      await page.ClickAsync("[data-testid=switch-guided]");
      await page.ClickAsync("[data-testid=close-settings]");
      await Assertions.Expect(page.Locator("[data-testid=settings-sheet]")).ToHaveCountAsync(0);
      await Assertions.Expect(page.Locator("[data-testid=status-detail]")).ToHaveTextAsync("Your team is winning this trick");
      await Assertions.Expect(page.Locator("[data-testid=table] [data-testid=trick-area] [data-testid^=trick-] .win-us [data-testid=crown]")).ToHaveCountAsync(1);
      await Assertions.Expect(page.Locator("[data-testid=hand] [data-testid=card-note]")).ToHaveCountAsync(hinted);
    }, theme);
  }

  [Theory]
  [InlineData("wood")]
  [InlineData("neon")]
  public async Task NameTheOpponentWinningTheTrick(string theme)
  {
    using var api = app.Api();
    var (table, viewer, _) = await PlayUntilAsync(api, partnerWinning: false);

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, $"27-turn-opponent-winning-{theme}", table.Path(viewer), async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
      await Assertions.Expect(page.Locator("[data-testid=status-detail]")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex(" is winning with "));
      await Assertions.Expect(page.Locator("[data-testid=table] [data-testid=trick-area] [data-testid^=trick-] .win-them [data-testid=crown]")).ToHaveCountAsync(1);
    }, theme);
  }

  private sealed record Table(int Code, int Dealer, Dictionary<int, int> BySeat, Dictionary<int, string> Names)
  {
    public string Path(int player) => $"/games/{Code}/play?playerId={player}";
  }

  private static async Task<Table> DealtAsync(HttpClient api)
  {
    var code = (await ReadAsync(await api.PostAsync("/api/games", content: null))).GetProperty("gameId").GetInt32();
    var bySeat = new Dictionary<int, int>();
    var names = new Dictionary<int, string>();
    foreach (var (name, team) in new[] { ("Alice", "NorthSouth"), ("Bob", "EastWest"), ("Carol", "NorthSouth"), ("Dave", "EastWest") })
    {
      var joined = await ReadAsync(await api.PostAsJsonAsync($"/api/games/{code}/players", new { name, team }));
      var id = joined.GetProperty("playerId").GetInt32();
      bySeat[joined.GetProperty("seat").GetInt32()] = id;
      names[id] = name;
    }
    foreach (var id in bySeat.Values)
      (await api.PostAsync($"/api/games/{code}/players/{id}/ready", content: null)).EnsureSuccessStatusCode();

    var dealer = (await ReadAsync(await api.GetAsync($"/api/games/{code}"))).GetProperty("dealer").GetInt32();
    (await api.PostAsJsonAsync($"/api/games/{code}/hands", new { playerId = bySeat[dealer] })).EnsureSuccessStatusCode();
    return new Table(code, dealer, bySeat, names);
  }

  /// <summary>
  /// Bids one (spades trump), then plays trick by trick. At the start of each trick it looks at the next three
  /// hands and picks a lead and a second card so that the leader (the third player's partner) is winning, with a
  /// card the third player could beat if possible, or so that the second player (an opponent) is winning. When no
  /// such pair exists the trick is played out and the next one tried. Returns the table, the third player (to
  /// play next) and how many of their cards would beat their partner.
  /// </summary>
  private static async Task<(Table Table, int Viewer, int Hinted)> PlayUntilAsync(HttpClient api, bool partnerWinning)
  {
    var table = await DealtAsync(api);
    var order = Enumerable.Range(1, 4).Select(i => table.BySeat[(table.Dealer + i) % 4]).ToArray();
    foreach (var (id, bid) in order.Zip(["One", "Pass", "Pass", "Pass"]))
      (await api.PostAsJsonAsync($"/api/games/{table.Code}/players/{id}/bids", new { bid })).EnsureSuccessStatusCode();
    (await api.PostAsJsonAsync($"/api/games/{table.Code}/players/{order[0]}/trump", new { suit = "Spades" })).EnsureSuccessStatusCode();

    const Suit trump = Suit.Spades;
    for (var trick = 0; trick < 6; trick++)
    {
      var leader = (await ReadAsync(await api.GetAsync($"/api/games/{table.Code}"))).GetProperty("currentSeat").GetInt32();
      var players = Enumerable.Range(0, 4).Select(i => table.BySeat[(leader + i) % 4]).ToArray();
      var hands = new List<List<Card>>();
      foreach (var player in players)
        hands.Add([.. (await ReadAsync(await api.GetAsync($"/api/games/{table.Code}?playerId={player}"))).GetProperty("hand")
          .EnumerateArray().Select(c => Card.Parse(c.GetString()!))]);

      var choices =
        from lead in hands[0]
        from second in Trumps.LegalPlays(hands[1], lead, trump)
        let leaderWins = Trumps.WinningPlay([lead, second], trump) == 0
        where leaderWins == partnerWinning
        let beating = Trumps.LegalPlays(hands[2], lead, trump).Count(c => Trumps.WinningPlay([lead, second, c], trump) == 2)
        orderby partnerWinning ? (beating > 0 ? 0 : 1) : 0
        select (Lead: lead, Second: second, Beating: beating);

      if (choices.FirstOrDefault() is { Lead: not null } pick)
      {
        await PlayAsync(api, table, players[0], pick.Lead);
        await PlayAsync(api, table, players[1], pick.Second);
        return (table, players[2], partnerWinning ? pick.Beating : 0);
      }

      Card? led = null;
      for (var i = 0; i < 4; i++)
      {
        var card = Trumps.LegalPlays(hands[i], led, trump)[0];
        led ??= card;
        await PlayAsync(api, table, players[i], card);
      }
    }

    throw new InvalidOperationException("No trick in the hand could be set up as wanted.");
  }

  private static async Task PlayAsync(HttpClient api, Table table, int player, Card card) =>
    (await api.PostAsJsonAsync($"/api/games/{table.Code}/players/{player}/cards", new { card = card.ToString() })).EnsureSuccessStatusCode();

  private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
  {
    response.EnsureSuccessStatusCode();
    return await response.Content.ReadFromJsonAsync<JsonElement>();
  }
}
