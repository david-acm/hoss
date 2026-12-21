using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Features.CreateGame;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;

namespace Hoss.E2eTests;

/// <summary>
/// The end of a hand and the end of the game in a real browser. The four players sit down and play
/// through the API (North-South bids one each hand, the others pass, spades are trump, and each player
/// plays the first card the server accepts), so the test needs no game rules of its own. Browsers open
/// the table at the moments that matter: after the first hand is scored (the summary modal, the
/// dealer dealing from it, and the deal closing it on a waiting player's phone) and once a team reaches 31 (the game-won screen with the hand-by-hand history,
/// the rematch two browsers end up in together, and HOME).
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class SummaryShould(HossAppFixture app)
{
  private const int MaxHands = 60;

  [Fact]
  public async Task ShowEachHandsResultThenTheWinnersWithAWayOn()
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

    // Hand 1, scored: everyone sees the result first. Alice (North-South, who bid) sees it as ours.
    await PlayHandAsync(api, code, ids);
    var game = await GameAsync(api, code);
    game.Stage.Should().Be(GameStage.ReadyToDeal);
    var alice = ids[0];
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "07-hand-summary", $"/games/{code}/play?playerId={alice}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync();
      await Assertions.Expect(page.Locator("[data-testid=summary-line]")).ToHaveTextAsync(new System.Text.RegularExpressions.Regex("bid 1 \u2660\uFE0E · took"));   // with the hand's trump, spades
      // A dealer's NEXT HAND takes the focus once the 7 s cool-down has run (HandSummaryModal.CoolDown).
      await Assertions.Expect(page.Locator("[data-testid=next-hand]")).ToBeFocusedAsync(new() { Timeout = 15_000 });
    });

    // A player who doesn't deal still has the summary up, on a phone.
    var waiting = await OpenAsync(code, ids[(game.Dealer!.Value + 1) % Seat.Count], Screens.Viewports[0]);
    await Assertions.Expect(waiting.Locator("[data-testid=hand-summary]")).ToBeVisibleAsync();
    await Assertions.Expect(waiting.Locator("[data-testid=next-hand]")).ToHaveTextAsync("CONTINUE");
    await FrameAsync(waiting, "07-summary-closes-on-deal-1-before");

    // The dealer deals the next hand straight from the summary.
    var dealer = await OpenAsync(code, ids[game.Dealer!.Value]);
    await dealer.ClickAsync("[data-testid=next-hand]");
    await Assertions.Expect(dealer.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Bidding");
    await Assertions.Expect(dealer.Locator("[data-testid=hand-summary]")).ToHaveCountAsync(0);
    await dealer.Context.CloseAsync();

    // The deal closes the waiting player's summary by itself, and they see their new hand dealt.
    await Assertions.Expect(waiting.Locator("[data-testid=game]")).ToHaveAttributeAsync("data-stage", "Bidding");
    await Assertions.Expect(waiting.Locator("[data-testid=hand] [data-motion=dealt]")).ToHaveCountAsync(6);
    await FrameAsync(waiting, "07-summary-closes-on-deal-2-dealing", animations: true);
    await Assertions.Expect(waiting.Locator("[data-testid=hand-summary]")).ToHaveCountAsync(0);
    await Assertions.Expect(waiting.Locator("[data-testid=game]")).Not.ToHaveAttributeAsync("data-summary", new Regex("."));
    await FrameAsync(waiting, "07-summary-closes-on-deal-3-after");
    await waiting.Context.CloseAsync();

    // Play on until a team reaches 31.
    for (var hand = 2; (await GameAsync(api, code)).Stage != GameStage.Finished; hand++)
    {
      hand.Should().BeLessThan(MaxHands, "North-South bids one every hand, so they reach 31 long before this");
      await PlayHandAsync(api, code, ids);
    }

    var finished = await GameAsync(api, code);
    finished.Winner.Should().Be(Team.NorthSouth);
    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "08-game-won", $"/games/{code}/play?playerId={alice}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=won-headline]")).ToHaveTextAsync("WE WIN!");
      await Assertions.Expect(page.Locator("[data-testid=history-row]").Last)
        .ToHaveAttributeAsync("data-hand", finished.History[^1].HandNumber.ToString());
      await Assertions.Expect(page.Locator("[data-testid=play-again]")).ToHaveTextAsync("PLAY AGAIN");
      await Assertions.Expect(page.Locator("[data-testid=home]")).ToBeVisibleAsync();
      await Screens.AssertSparklesClearOfTheTitleAsync(page);
    });

    await Screens.CaptureAsync(app.Browser, app.BaseUrl, "08-game-won-neon", $"/games/{code}/play?playerId={alice}", async page =>
    {
      await Assertions.Expect(page.Locator("[data-testid=history-row]").Last).ToBeVisibleAsync();
      await page.WaitForFunctionAsync("getComputedStyle(document.documentElement).getPropertyValue('--hoss-font').includes('Inter')");
      await Screens.AssertSparklesClearOfTheTitleAsync(page);
    }, theme: "neon");

    // PLAY AGAIN starts the rematch: Alice lands in its lobby, still seated. Bob, on the won screen, sees
    // JOIN REMATCH live and lands in the same lobby, in his own seat.
    var bob = await OpenAsync(code, ids[1]);
    await Assertions.Expect(bob.Locator("[data-testid=won-headline]")).ToHaveTextAsync("THEY WIN");
    var again = await OpenAsync(code, alice);
    await again.ClickAsync("[data-testid=play-again]");
    await again.WaitForURLAsync(new Regex($@"/games/\d+\?playerId={alice}$"));
    var rematch = new Regex(@"/games/(\d+)\?").Match(again.Url).Groups[1].Value;
    rematch.Should().NotBe(code);
    await Assertions.Expect(again.Locator("[data-testid=lobby]")).ToBeVisibleAsync();
    await Assertions.Expect(again.Locator("[data-testid=ready]")).ToBeVisibleAsync();

    await Assertions.Expect(bob.Locator("[data-testid=play-again]")).ToHaveTextAsync("JOIN REMATCH");
    await bob.ClickAsync("[data-testid=play-again]");
    await bob.WaitForURLAsync(new Regex($@"/games/{rematch}\?playerId={ids[1]}$"));
    await Assertions.Expect(bob.Locator("[data-testid=game-code]")).ToContainTextAsync(rematch);
    await Assertions.Expect(bob.Locator("[data-testid=ready]")).ToBeVisibleAsync();

    var next = await GameAsync(api, rematch);
    next.Stage.Should().Be(GameStage.Lobby);
    next.Players.Select(p => (p.PlayerId, p.Seat, p.Ready)).Should().BeEquivalentTo(ids.Select(i => (i.Value, i.Key, false)));
    await again.Context.CloseAsync();

    // HOME goes to the landing page.
    await bob.GotoAsync($"/games/{code}/play?playerId={ids[1]}");
    await bob.ClickAsync("[data-testid=home]");
    await bob.WaitForURLAsync(app.BaseUrl + "/");
  }

  private async Task<IPage> OpenAsync(string code, int playerId, (string Name, int Width, int Height)? viewport = null)
  {
    var context = await app.Browser.NewContextAsync(viewport is var (_, width, height)
      ? new() { BaseURL = app.BaseUrl, ViewportSize = new() { Width = width, Height = height }, HasTouch = true }
      : new() { BaseURL = app.BaseUrl });
    await SeatBook.RememberIn(context, $"/games/{code}/play?playerId={playerId}");
    var page = await context.NewPageAsync();
    await page.GotoAsync($"/games/{code}/play?playerId={playerId}");
    return page;
  }

  /// <summary>A frame of the page as it is now, into test-results/screenshots (mid-motion with <paramref name="animations"/>).</summary>
  private static async Task FrameAsync(IPage page, string step, bool animations = false)
  {
    Directory.CreateDirectory(Screens.Directory);
    await page.ScreenshotAsync(new()
    {
      Path = Path.Combine(Screens.Directory, $"{step}-mobile.png"),
      Animations = animations ? ScreenshotAnimations.Allow : ScreenshotAnimations.Disabled,
    });
  }

  /// <summary>Deals (if needed), bids, names trump and plays six tricks through the API.</summary>
  internal static async Task PlayHandAsync(HttpClient api, string code, IReadOnlyDictionary<int, int> ids)
  {
    for (var step = 0; step < 100; step++)
    {
      var game = await GameAsync(api, code);
      var seat = game.CurrentSeat ?? -1;
      switch (game.Stage)
      {
        case GameStage.ReadyToDeal when step == 0:   // a fresh hand to deal; later, ReadyToDeal means this hand was scored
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
          return;   // scored: ReadyToDeal for the next dealer, or Finished
      }
    }

    throw new InvalidOperationException("The hand did not finish.");
  }

  /// <summary>Plays the first card of the player's hand that the server accepts (a 400 changes nothing).</summary>
  internal static async Task PlayAnyCardAsync(HttpClient api, string code, int playerId)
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

  internal static async Task<string> CreateGameAsync(HttpClient api)
  {
    for (var attempt = 0; attempt < 3; attempt++)
    {
      using var response = await api.PostAsync("/api/games", null);
      if (response.StatusCode != HttpStatusCode.Conflict)
        return (await ReadAsync<CreateGameResponse>(response)).GameId.ToString();
    }

    throw new InvalidOperationException("Couldn't create a game.");
  }

  internal static async Task<GameResponse> GameAsync(HttpClient api, string code) =>
    await ReadAsync<GameResponse>(await api.GetAsync($"/api/games/{code}"));

  internal static async Task PostAsync(HttpClient api, string path, object body)
  {
    using var response = await api.PostAsJsonAsync(path, body);
    response.EnsureSuccessStatusCode();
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
