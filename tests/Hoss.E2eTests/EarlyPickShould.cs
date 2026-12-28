using System.Net.Http.Json;
using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.E2eTests;

/// <summary>
/// Choosing a card before your turn in a real browser (owner, Dec 26), on the phones and a desktop: once a trick is led the
/// cards that won't follow are grayed out at once, a card chosen before that and now ruled out goes back down, and one that
/// may be played waits, raised, for your turn, when a single tap on PLAY plays it. The others' moves are made through the API.
/// </summary>
[Collection(nameof(E2eCollection))]
[Trait("Category", "E2E")]
public sealed class EarlyPickShould(HossAppFixture app)
{
  private const Suit Trump = Suit.Spades;

  [Theory]
  [InlineData("mobile", 390, 844, "wood")]
  [InlineData("se-safari", 375, 553, "neon")]
  [InlineData("large", 1920, 1080, "wood")]
  public async Task GrayOutWhatWontFollowAndPlayTheCardChosenEarlyOnYourTurnOnly(string name, int width, int height, string theme)
  {
    using var api = app.Api();
    var (code, seats) = await IntoPlayAsync(api);
    var (lead, second, viewer, wrong, right) = await PickTrickAsync(api, code, seats);

    await using var context = await app.Browser.NewContextAsync(new()
    {
      BaseURL = app.BaseUrl,
      ViewportSize = new() { Width = width, Height = height },
      HasTouch = true,
    });
    var path = $"/games/{code}/play?playerId={viewer}";
    await SeatBook.RememberIn(context, path);
    await context.AddInitScriptAsync($"localStorage.setItem('hoss-theme', '{theme}');");
    var page = await context.NewPageAsync();
    await page.GotoAsync(path);
    var play = page.Locator("[data-testid=play]");

    // Nothing is led yet, so nothing is ruled out: choose a card that will turn out not to follow.
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToContainTextAsync("Waiting for");
    await Assertions.Expect(page.Locator("[data-testid=hand] [data-state=unplayable]")).ToHaveCountAsync(0);
    await Card(page, wrong).ClickAsync();
    await Assertions.Expect(Card(page, wrong)).ToHaveAttributeAsync("data-state", "selected");
    await Assertions.Expect(play).ToBeDisabledAsync();

    // The lead rules it out: it goes down, grayed out like the others, and says what to follow.
    await PlayAsync(api, code, lead);
    await Assertions.Expect(Card(page, wrong)).ToHaveAttributeAsync("data-state", "unplayable");
    await Assertions.Expect(Card(page, wrong).Locator("[data-testid=card-hint]")).ToContainTextAsync("Follow");
    await Assertions.Expect(Card(page, right)).ToHaveAttributeAsync("data-state", "normal");
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToContainTextAsync("Waiting for");

    await Card(page, right).ClickAsync();
    await Assertions.Expect(Card(page, right)).ToHaveAttributeAsync("data-state", "selected");
    await Assertions.Expect(play).ToBeDisabledAsync();
    await ShootAsync(page, $"63-early-pick-waiting-{theme}-{name}", width, height);

    // Your turn: the card is still only chosen, and PLAY is ready for it.
    await PlayAsync(api, code, second);
    await Assertions.Expect(page.Locator("[data-testid=status]")).ToHaveTextAsync("PICK A CARD TO PLAY");
    await Assertions.Expect(Card(page, right)).ToHaveAttributeAsync("data-state", "selected");
    await Assertions.Expect(play).ToBeEnabledAsync();
    (await GameAsync(api, code, viewer)).Hand.Should().Contain(right, "a card chosen early never plays itself");
    await ShootAsync(page, $"63-early-pick-your-turn-{theme}-{name}", width, height);

    await play.ClickAsync();
    await Assertions.Expect(page.Locator($"[data-testid=trick-bottom] [data-testid=card-{right}]")).ToBeVisibleAsync();
  }

  private static ILocator Card(IPage page, Card card) => page.Locator($"[data-testid=hand] [data-testid=card-{card}]");

  private static async Task ShootAsync(IPage page, string file, int width, int height)
  {
    System.IO.Directory.CreateDirectory(Screens.Directory);
    await page.ScreenshotAsync(new() { Path = Path.Join(Screens.Directory, $"{file}.png"), Animations = ScreenshotAnimations.Disabled });
    (await page.EvaluateAsync<int[]>("() => [document.documentElement.scrollWidth, document.documentElement.scrollHeight]"))
      .Should().Equal([width, height], "the table never scrolls");
  }

  /// <summary>Four people, dealt; the first bidder has it at one, spades are trump, and they lead next.</summary>
  private static async Task<(int Code, Dictionary<int, int> Seats)> IntoPlayAsync(HttpClient api)
  {
    var code = await NewGame.CreateAsync(api);
    var seats = new Dictionary<int, int>();
    foreach (var (player, team) in new[] { ("Ana", Team.NorthSouth), ("Ben", Team.EastWest), ("Cy", Team.NorthSouth), ("Dee", Team.EastWest) })
    {
      var joined = await api.PostAsJsonAsync($"/api/games/{code}/players", new { name = player, team = team.ToString() });
      joined.EnsureSuccessStatusCode();
      var seat = (await joined.Content.ReadFromJsonAsync<Hoss.Features.JoinGame.JoinGameResponse>())!;
      seats[seat.Seat] = seat.PlayerId;
    }
    foreach (var id in seats.Values)
      await PostAsync(api, $"/api/games/{code}/players/{id}/ready", new { });
    await PostAsync(api, $"/api/games/{code}/hands", new { playerId = seats[(await GameAsync(api, code)).Dealer!.Value] });
    foreach (var bid in new[] { "One", "Pass", "Pass", "Pass" })
      await PostAsync(api, $"/api/games/{code}/players/{seats[(await GameAsync(api, code)).CurrentSeat!.Value]}/bids", new { bid });
    await PostAsync(api, $"/api/games/{code}/players/{seats[(await GameAsync(api, code)).CurrentSeat!.Value]}/trump", new { suit = Trump.ToString() });
    return (code, seats);
  }

  /// <summary>
  /// A lead that the third player must follow with some of their cards but not all, played out trick by trick until there is
  /// one: the lead, the second player's card, the third player, a card of theirs the lead rules out and one that follows.
  /// </summary>
  private static async Task<((int Player, Card Card) Lead, (int Player, Card Card) Second, int Viewer, Card Wrong, Card Right)> PickTrickAsync(
    HttpClient api, int code, Dictionary<int, int> seats)
  {
    for (var trick = 0; trick < 5; trick++)
    {
      var leader = (await GameAsync(api, code)).CurrentSeat!.Value;
      var players = Enumerable.Range(0, 4).Select(i => seats[(leader + i) % 4]).ToArray();
      var hands = new List<IReadOnlyList<Card>>();
      foreach (var player in players)
        hands.Add((await GameAsync(api, code, player)).Hand);

      foreach (var lead in hands[0])
      {
        var follows = Trumps.LegalPlays(hands[2], lead, Trump);
        if (follows.Count < hands[2].Count)
          return ((players[0], lead), (players[1], Trumps.LegalPlays(hands[1], lead, Trump)[0]), players[2], hands[2].First(c => !follows.Contains(c)), follows[0]);
      }

      Card? led = null;
      for (var i = 0; i < 4; i++)
      {
        var card = Trumps.LegalPlays(hands[i], led, Trump)[0];
        led ??= card;
        await PlayAsync(api, code, (players[i], card));
      }
    }

    throw new InvalidOperationException("No lead of this hand rules out some of the third player's cards.");
  }

  private static Task PlayAsync(HttpClient api, int code, (int Player, Card Card) move) =>
    PostAsync(api, $"/api/games/{code}/players/{move.Player}/cards", new { card = move.Card.ToString() });

  private static async Task PostAsync(HttpClient api, string path, object body) => (await api.PostAsJsonAsync(path, body)).EnsureSuccessStatusCode();

  private static async Task<GameResponse> GameAsync(HttpClient api, int code, int? player = null) =>
    (await api.GetFromJsonAsync<GameResponse>($"/api/games/{code}{(player is { } id ? $"?playerId={id}" : "")}"))!;
}
