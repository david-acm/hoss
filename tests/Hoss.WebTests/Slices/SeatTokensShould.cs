using Alba;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.JoinGame;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;

namespace Hoss.WebTests.Slices;

/// <summary>
/// The seat token at the wire (docs/decisions/0005-seat-tokens.md): every seat move needs its seat's token in
/// <c>X-Hoss-Seat</c> (403 otherwise), and only the token shows a seat's cards. These requests set the header
/// themselves, so the harness's <see cref="SeatKeys"/> stays out of the way.
/// </summary>
public class SeatTokensShould(AppFixture fixture) : IntegrationTest(fixture)
{
  /// <summary>Every route a seat moves on, with a body each would take (the check runs before the decider).</summary>
  public static TheoryData<string, string?> SeatMoves => new()
  {
    { "ready", null },
    { "bids", """{"bid":"Pass"}""" },
    { "trump", """{"suit":"Hearts"}""" },
    { "partner-card", """{"request":"Skip"}""" },
    { "given-card", """{"card":"JS"}""" },
    { "cards", """{"card":"JS"}""" },
    { "rematch", null },
    { "leave", null },
    { "replace-with-bot", """{"seat":1,"level":"Easy"}""" },
    { "return", null },
    { "bots", """{"team":"EastWest","level":"Easy"}""" },
    { "bot-level", """{"seat":1,"level":"Medium"}""" },
  };

  [Theory]
  [MemberData(nameof(SeatMoves))]
  public async Task Answer_403_and_append_nothing_for_a_seat_move_without_the_token(string move, string? body)
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    var before = (await EventsOf(gameId)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Text(body ?? "").ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/{move}");
      s.WithRequestHeader("Content-Type", "application/json");
      s.WithRequestHeader(SeatToken.Header, "");
      s.StatusCodeShouldBe(403);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(SeatGuard.Title);
    (await EventsOf(gameId)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  /// <summary>
  /// A move's body is read before the seat check, so one nobody can read is a 400 with or without the token: it says
  /// nothing about the seat, and nothing runs.
  /// </summary>
  [Theory]
  [InlineData("bids")]
  [InlineData("trump")]
  [InlineData("partner-card")]
  [InlineData("given-card")]
  [InlineData("cards")]
  [InlineData("replace-with-bot")]
  [InlineData("bots")]
  [InlineData("bot-level")]
  public async Task Answer_400_and_append_nothing_for_a_body_it_cannot_read_even_without_the_token(string move)
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    var before = (await EventsOf(gameId)).Count;

    await Host.Scenario(s =>
    {
      s.Post.Text("not json").ToUrl($"/api/games/{gameId}/players/{ann.PlayerId}/{move}");
      s.WithRequestHeader("Content-Type", "application/json");
      s.WithRequestHeader(SeatToken.Header, "");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await EventsOf(gameId)).Should().HaveCount(before);
  }

  [Fact]
  public async Task Answer_403_for_a_wrong_token() =>
    await Ready(await Host.JoinAsync(await Host.CreateGameAsync(), "Ann", Team.NorthSouth), token: "a-guessed-token", status: 403);

  [Fact]
  public async Task Answer_403_for_another_seats_token()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    var bob = await Host.JoinAsync(gameId, "Bob", Team.EastWest);

    await Ready(ann, bob.SeatToken, status: 403);
  }

  [Fact]
  public async Task Take_the_move_with_the_seats_token()
  {
    var ann = await Host.JoinAsync(await Host.CreateGameAsync(), "Ann", Team.NorthSouth);

    await Ready(ann, ann.SeatToken, status: 200);

    (await SnapshotOf(ann.GameId))!.Player(new PlayerId(ann.PlayerId))!.Ready.Should().BeTrue();
  }

  [Fact]
  public async Task Answer_403_when_the_dealer_named_in_the_body_comes_without_their_token()
  {
    var table = await Host.ReadyTableAsync();

    await Host.Scenario(s =>
    {
      s.Post.Json(new Hoss.Features.DealHand.DealHand(new PlayerId(table.Bob.PlayerId))).ToUrl($"/api/games/{table.GameId}/hands");
      s.WithRequestHeader(SeatToken.Header, table.Ann.SeatToken);
      s.StatusCodeShouldBe(403);
    });
  }

  [Fact]
  public async Task Keep_a_seat_taken_before_seat_tokens_open_without_one()
  {
    var gameId = await Host.SeedGameAsync(515_151, Seeded.Dealt);

    await Host.ExecuteAndWaitAsync(() => Host.Scenario(s =>
    {
      s.Post.Json(new { bid = "One" }).ToUrl($"/api/games/{gameId}/players/{Seeded.Cid.Value}/bids");
      s.StatusCodeShouldBeOk();
    }));
  }

  [Fact]
  public async Task Answer_403_for_a_move_made_for_a_bot_over_http()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    var bot = await Host.AddBotAsync(gameId, ann.PlayerId, Team.EastWest, BotLevel.Easy);

    await Host.Scenario(s =>
    {
      s.Post.Url($"/api/games/{gameId}/players/{bot.PlayerId}/leave");
      s.StatusCodeShouldBe(403);
    });
  }

  [Fact]
  public async Task Show_a_seats_cards_only_with_its_token()
  {
    var table = await Host.ReadyTableAsync();
    await Host.DealAsync(table.GameId, table.Bob.PlayerId);
    var url = $"/api/games/{table.GameId}?playerId={table.Dee.PlayerId}";

    (await View(url, table.Dee.SeatToken)).Hand.Should().HaveCount(6);
    (await View(url, token: "")).Hand.Should().BeEmpty();
    (await View(url, table.Ann.SeatToken)).Hand.Should().BeEmpty();
    (await View(url, token: "")).Players.Select(p => p.Cards).Should().Equal(6, 6, 6, 6);   // the public view, not a 403
  }

  [Fact]
  public async Task Tell_a_seat_which_cards_will_follow_only_with_its_token()
  {
    var table = await Host.BiddingWonByCidAsync();
    await Host.SelectTrumpAsync(table.GameId, table.Cid.PlayerId, Suit.Hearts);
    await Host.PlayCardAsync(table.GameId, table.Cid.PlayerId, (await SnapshotOf(table.GameId))!.Hands[new Seat(2)][0]);
    var url = $"/api/games/{table.GameId}?playerId={table.Ann.PlayerId}";   // Cid led, Dee is next, then Ann

    (await View(url, table.Ann.SeatToken)).NextPlays.Should().NotBeEmpty();
    (await View(url, token: "")).NextPlays.Should().BeEmpty("no token: the public view, which holds nobody's cards");
    (await View(url, token: "a-guessed-token")).NextPlays.Should().BeEmpty();
    (await View(url, table.Dee.SeatToken)).NextPlays.Should().BeEmpty("another seat's token opens only that seat");
  }

  private Task Ready(JoinGameResponse player, string token, int status) =>
    TrackAsync(() => Host.Scenario(s =>
    {
      s.Post.Url($"/api/games/{player.GameId}/players/{player.PlayerId}/ready");
      s.WithRequestHeader(SeatToken.Header, token);
      s.StatusCodeShouldBe(status);
    }));

  private async Task<GameResponse> View(string url, string token) =>
    (await (await Host.Scenario(s =>
    {
      s.Get.Url(url);
      s.WithRequestHeader(SeatToken.Header, token);
    })).ReadAsJsonAsync<GameResponse>())!;
}
