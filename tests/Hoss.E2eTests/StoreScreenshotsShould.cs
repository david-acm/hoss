using System.Buffers.Binary;
using System.Net.Http.Json;
using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using static Hoss.E2eTests.PhoneFitShould;

namespace Hoss.E2eTests;

/// <summary>
/// The App Store screenshots (store/README.md): one story of six frames (the table mid-trick against bots, bidding, the
/// landing page, the hand summary, the lobby with its invite, the game won) at the store's two required sizes, iPhone 6.9"
/// (440×956 at 3x: 1320×2868) and iPad 13" (1032×1376 at 2x: 2064×2752), in both themes, in English and Spanish. Out of
/// season (no Christmas), on the E2E host's one deck (<see cref="SeededDeck"/>), with made-up names (Ana, Ben, Cy, Dee and
/// the bots' own), every feature flag on as in production. Frames go to
/// <c>test-results/store/&lt;locale&gt;/&lt;device&gt;/NN-name-theme.png</c>, each checked not to scroll.
/// Never per PR: its own category (no E2E shard lists it), and it does nothing unless <c>HOSS_STORE_SHOTS=1</c>, so a full
/// local run of the E2E project stays as long as before. <c>.github/workflows/store-screenshots.yml</c> runs it by hand.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "StoreScreenshots")]
public sealed class StoreScreenshotsShould(HossAppFixture app)
{
  public const string Switch = "HOSS_STORE_SHOTS";

  private const int MaxHands = 60;

  /// <summary>The store's two required screenshot sizes: the CSS viewport and the device pixel ratio.</summary>
  private static readonly (string Name, int Width, int Height, int Scale)[] Devices =
  [
    ("iphone-6.9", 440, 956, 3),
    ("ipad-13", 1032, 1376, 2),
  ];

  private static readonly (string Folder, string Language, string Locale)[] Locales =
  [
    ("en-US", "en", "en-US"),
    ("es-MX", "es", "es-MX"),
  ];

  private static readonly string[] Themes = ["wood", "neon"];

  public static string Directory { get; } = Path.Combine(Screens.RepositoryRoot(), "test-results", "store");

  [Fact]
  public async Task CaptureTheListingStory()
  {
    if (Environment.GetEnvironmentVariable(Switch) != "1")
      return;   // by hand only: store/README.md

    using var season = app.InSeason(Ui.Theme.Season.None);
    // Production has every flag on; the rate limits stay off here, as the host's own calls all come from one address.
    using var flags = app.WithFlags([.. HossFeatures.Defaults.Keys.Where(name => name != HossFeatures.RateLimits)]);
    using var api = app.Api();

    // 01: the table mid-trick, Ana with three bots: the trick on the felt waits for her card.
    var (botGame, ana) = await BotTableMidTrickAsync(api);
    await CaptureAsync("01-table", Table(botGame, ana), async (page, es) =>
    {
      await page.Locator("[data-testid=hand] button[data-state=normal]").First.ClickAsync(new() { Timeout = 10_000 });
      await Assertions.Expect(page.Locator("[data-testid=play]")).ToBeEnabledAsync();
      await Assertions.Expect(page.Locator("[data-testid=trick-area] [data-testid=card-tag]").First).ToContainTextAsync(es ? "GANA" : "WINNING");
    });

    // 02: bidding at a table of four people: two bids on the felt, Ana's turn.
    var (code, ids) = await SeatAsync(api);
    var ana4 = ids[0];
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = ids[(await GameAsync(api, code)).Dealer!.Value] });
    foreach (var bid in new[] { "Two", "Three" })
    {
      var seat = (await GameAsync(api, code)).CurrentSeat!.Value;
      if (seat == 0)
        break;
      await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid });
    }
    await CaptureAsync("02-bidding", Table(code, ana4), async (page, es) =>
    {
      await page.Locator("[data-testid=bid-pad]").WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync(es ? "TU APUESTA" : "YOUR BID");
    });

    // 03: the landing page, a name typed.
    await CaptureAsync("03-landing", "/", async (page, es) =>
    {
      await page.Locator("[data-testid=play-bots]").WaitForAsync();
      await page.Locator("#name").FillAsync("Ana");
      await page.Locator("body").ClickAsync(new() { Position = new() { X = 2, Y = 2 } });   // the field lets go of the focus
    });

    // 04: the hand summary: Ana bids four, names her longest suit and the hand is played out.
    await PostAsync(api, $"/api/games/{code}/players/{ana4}/bids", new { bid = "Four" });
    await PlayHandAsync(api, code, ids, trumpFor: async () => await LongestSuitAsync(api, code, ana4));
    await CaptureAsync("04-hand-summary", Table(code, ana4), async (page, es) =>
    {
      await page.Locator("[data-testid=hand-summary]").WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid=next-hand]")).ToBeEnabledAsync(new() { Timeout = 15_000 });
      await page.WaitForTimeoutAsync(7_500);   // the summary's cool-down bar runs out (HandSummaryModal.CoolDown)
    });

    // 05: the lobby with its invite: Ana hosts, Ben joined the other team, a bot is Ana's partner.
    var (lobby, host) = await LobbyAsync(api);
    await CaptureAsync("05-lobby", $"/games/{lobby}?playerId={host}", async (page, es) =>
    {
      await Assertions.Expect(page.Locator("[data-testid=copy-link]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=ready]")).ToBeEnabledAsync();
    });

    // 06: the game won, from the winners' side.
    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(MaxHands, "a team that makes two most hands reaches 31 long before this");
      await PlayHandAsync(api, code, ids);
    }
    var winner = (await GameAsync(api, code)).Winner == Team.NorthSouth ? ids[0] : ids[1];   // Ana, or Ben if East-West won
    await CaptureAsync("06-game-won", Table(code, winner), async (page, es) =>
    {
      await page.Locator("[data-testid=history-row]").Last.WaitForAsync();
      await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToContainTextAsync(es ? "¡GANAMOS!" : "WE WIN!");
    });
  }

  /// <summary>
  /// Opens <paramref name="path"/> at each device, theme and language, prepares the page and saves the frame at the
  /// device's own pixels, which must be exactly the store's size (a taller one would mean the screen scrolls).
  /// </summary>
  private async Task CaptureAsync(string frame, string path, Func<IPage, bool, Task> ready)
  {
    var seen = SeenNotes();
    foreach (var (folder, language, locale) in Locales)
      foreach (var (device, width, height, scale) in Devices)
        foreach (var theme in Themes)
        {
          await using var context = await app.Browser.NewContextAsync(new()
          {
            BaseURL = app.BaseUrl,
            ViewportSize = new() { Width = width, Height = height },
            DeviceScaleFactor = scale,
            IsMobile = true,
            HasTouch = true,
            Locale = locale,
          });
          await SeatBook.RememberIn(context, path);
          var storage = new Dictionary<string, string>
          {
            ["hoss-theme"] = theme,
            ["hoss-settings"] = $$"""{"language":"{{language}}"}""",
            ["hoss-whats-new"] = seen,                // no "New since you last played" card
            ["hoss-reaction-hint"] = "shown",         // no first-time hint over the table
          };
          foreach (var (key, value) in storage)
            await context.AddInitScriptAsync($"localStorage.setItem({JsonSerializer.Serialize(key)}, {JsonSerializer.Serialize(value)});");
          var page = await context.NewPageAsync();
          await page.GotoAsync(path);
          var es = language == "es";
          await ready(page, es);
          (await page.EvaluateAsync<string>("document.documentElement.lang")).Should().Be(language);
          await page.EvaluateAsync("document.fonts.ready");
          await page.WaitForFunctionAsync(Settled);

          var dir = Path.Combine(Directory, folder, device);
          System.IO.Directory.CreateDirectory(dir);
          var png = await page.ScreenshotAsync(new()
          {
            Path = Path.Combine(dir, $"{frame}-{theme}.png"),
            FullPage = true,
            Animations = ScreenshotAnimations.Disabled,
          });
          var (pngWidth, pngHeight) = (BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4)));
          (pngWidth, pngHeight).Should().Be((width * scale, height * scale), $"{frame} fits the {device} screen with no scroll ({theme}, {folder})");
        }
  }

  /// <summary>Every release note's id: a device that has seen them all is offered no "New since you last played" card.</summary>
  private static string SeenNotes() =>
    string.Join(' ', System.IO.Directory.GetFiles(Path.Combine(Screens.RepositoryRoot(), "release-notes"), "*.md").Select(Path.GetFileNameWithoutExtension));

  private static string Table(int code, int playerId) => $"/games/{code}/play?playerId={playerId}";

  /// <summary>A new game with Ana and Cy (North-South) and Ben and Dee (East-West) seated (seats 0-3) and ready.</summary>
  private static async Task<(int Code, Dictionary<int, int> Ids)> SeatAsync(HttpClient api)
  {
    var code = await CreateAsync(api);
    var ids = new Dictionary<int, int>();
    foreach (var (name, team) in new[] { ("Ana", "NorthSouth"), ("Ben", "EastWest"), ("Cy", "NorthSouth"), ("Dee", "EastWest") })
    {
      var joined = await PostAsync(api, $"/api/games/{code}/players", new { name, team });
      ids[joined.GetProperty("seat").GetInt32()] = joined.GetProperty("playerId").GetInt32();
    }
    foreach (var id in ids.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", null);
    return (code, ids);
  }

  /// <summary>A lobby: Ana (the host) and a Medium bot on North-South, Ben on East-West and ready, one seat free.</summary>
  private static async Task<(int Code, int Host)> LobbyAsync(HttpClient api)
  {
    var code = await CreateAsync(api);
    var ana = (await PostAsync(api, $"/api/games/{code}/players", new { name = "Ana", team = "NorthSouth" })).GetProperty("playerId").GetInt32();
    await PostAsync(api, $"/api/games/{code}/players/{ana}/bots", new { team = "NorthSouth", level = "Medium" });
    var ben = (await PostAsync(api, $"/api/games/{code}/players", new { name = "Ben", team = "EastWest" })).GetProperty("playerId").GetInt32();
    await PostAsync(api, $"/api/games/{code}/players/{ben}/ready", null);
    return (code, ana);
  }

  /// <summary>
  /// Ana with three Medium bots, played (Ana passes, gives the first card a bot partner's Hoss asks that is accepted, and
  /// plays the first card accepted) until it is her card to play with every other active seat's card on the felt.
  /// </summary>
  private static async Task<(int Code, int Ana)> BotTableMidTrickAsync(HttpClient api)
  {
    var code = await CreateAsync(api);
    var joined = await PostAsync(api, $"/api/games/{code}/players", new { name = "Ana", team = "NorthSouth" });
    var ana = joined.GetProperty("playerId").GetInt32();
    var seat = joined.GetProperty("seat").GetInt32();
    foreach (var team in new[] { "NorthSouth", "EastWest", "EastWest" })
      await PostAsync(api, $"/api/games/{code}/players/{ana}/bots", new { team, level = "Medium" });
    await PostAsync(api, $"/api/games/{code}/players/{ana}/ready", null);

    var deadline = DateTime.UtcNow.AddMinutes(3);
    while (DateTime.UtcNow < deadline)
    {
      var game = await GameAsync(api, code);
      var mine = game.CurrentSeat == seat;
      switch (game.Stage)
      {
        case GameStage.ReadyToDeal when game.Dealer == seat:
          await TryPostAsync(api, $"/api/games/{code}/hands", new { playerId = ana });
          break;
        case GameStage.Bidding when mine:
          if (!await TryPostAsync(api, $"/api/games/{code}/players/{ana}/bids", new { bid = "Pass" }))
            await PostAsync(api, $"/api/games/{code}/players/{ana}/bids", new { bid = "One" });   // the dealer, stuck
          break;
        case GameStage.SelectingTrump when mine:
          await PostAsync(api, $"/api/games/{code}/players/{ana}/trump", new { suit = await LongestSuitAsync(api, code, ana) });
          break;
        case GameStage.Exchanging when mine:
          foreach (var card in (await HandAsync(api, code, ana)).Hand)
            if (await TryPostAsync(api, $"/api/games/{code}/players/{ana}/given-card", new { card }))
              break;
          break;
        case GameStage.Playing when mine:
          var others = game.SittingOut is null ? 3 : 2;
          if (game.CurrentTrick?.Plays.Count == others)
            return (code, ana);
          await PlayAnyCardAsync(api, code, ana);
          break;
        case GameStage.Finished:
          throw new InvalidOperationException("The bots' game ended before a full trick waited for Ana.");
        default:
          await Task.Delay(100);   // a bot's move
          break;
      }
    }

    throw new TimeoutException("No full trick waited for Ana within 3 minutes.");
  }

  /// <summary>
  /// Plays the hand out through the API: the first to bid bids two and the rest pass, trump is
  /// <paramref name="trumpFor"/> (spades by default) and each player plays their first card the server accepts.
  /// </summary>
  private static async Task PlayHandAsync(HttpClient api, int code, IReadOnlyDictionary<int, int> ids, Func<Task<string>>? trumpFor = null)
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
          var open = game.Bids.All(b => b.Bid == Bid.Pass);   // the first to bid opens with two, so both teams score
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/bids", new { bid = open ? "Two" : "Pass" });
          break;
        case GameStage.SelectingTrump:
          await PostAsync(api, $"/api/games/{code}/players/{ids[seat]}/trump", new { suit = trumpFor is null ? "Spades" : await trumpFor() });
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

  /// <summary>The suit the player holds most of (a jack counts toward its colour's other suit too, as a left bar would).</summary>
  private static async Task<string> LongestSuitAsync(HttpClient api, int code, int playerId)
  {
    var hand = (await HandAsync(api, code, playerId)).Hand;
    return new[] { "Spades", "Hearts", "Diamonds", "Clubs" }
      .OrderByDescending(suit => hand.Count(card => Counts(card.ToString(), suit)))
      .First();

    static bool Counts(string card, string suit)
    {
      var s = card[^1];
      var mine = suit[0];
      var sister = suit switch { "Spades" => 'C', "Clubs" => 'S', "Hearts" => 'D', _ => 'H' };
      return s == mine || (card.StartsWith('J') && s == sister);
    }
  }

  private static async Task<GameResponse> HandAsync(HttpClient api, int code, int playerId) =>
    await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}?playerId={playerId}"));

  private static async Task<bool> TryPostAsync(HttpClient api, string path, object body)
  {
    using var response = await api.PostAsJsonAsync(path, body);
    return response.IsSuccessStatusCode;
  }

  private static async Task<int> CreateAsync(HttpClient api)
  {
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await api.PostAsync("/api/games", null);
      if (response.IsSuccessStatusCode)
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("gameId").GetInt32();
    }

    throw new InvalidOperationException("Couldn't create a game.");
  }
}
