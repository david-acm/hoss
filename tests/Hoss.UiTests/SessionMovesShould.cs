using System.Text.Json;
using Hoss.Domain;
using Hoss.Features.AddBot;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.ChangeBotLevel;
using Hoss.Features.DealHand;
using Hoss.Features.GetGame;
using Hoss.Features.GivePartnerCard;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.ReplaceWithBot;
using Hoss.Features.SelectTrump;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// What <see cref="GameSession"/> does with every move of a seated player: sends it, says why when it is turned down, and
/// reads the table again. A move that loses a race is ConflictRetryShould's.
/// </summary>
public sealed class SessionMovesShould
{
  private const int Code = 4242, Alice = 1;
  private const string Seat = "/api/games/4242/players/1";

  private static readonly Card AceOfSpades = Card.Parse("AS");
  private static readonly PartnerAsk BestSpade = new(PartnerCardRequest.BestOf, Suit.Spades);

  private sealed record Move(Func<GameSession, Task> Send, string Path, object? Body = null);

  private static readonly Dictionary<string, Move> Moves = new()
  {
    ["add a bot"] = new(s => s.AddBotAsync(Team.EastWest, BotLevel.Hard), $"{Seat}/bots", new AddBotRequest(Team.EastWest, BotLevel.Hard)),
    ["change a bot's level"] = new(s => s.ChangeBotLevelAsync(1, BotLevel.Medium), $"{Seat}/bot-level", new ChangeBotLevelRequest(1, BotLevel.Medium)),
    ["ready"] = new(s => s.ReadyAsync(), $"{Seat}/ready"),
    ["deal"] = new(s => s.DealAsync(), "/api/games/4242/hands", new DealHand(new PlayerId(Alice))),
    ["bid"] = new(s => s.PlaceBidAsync(Bid.Four), $"{Seat}/bids", new BidRequest(Bid.Four)),
    ["name trump"] = new(s => s.SelectTrumpAsync(Suit.Hearts), $"{Seat}/trump", new TrumpRequest(Suit.Hearts)),
    ["ask for a card"] = new(s => s.AskPartnerCardAsync(BestSpade, AceOfSpades), $"{Seat}/partner-card",
      new PartnerCardBody(PartnerCardRequest.BestOf, Suit.Spades, AceOfSpades)),
    ["give a card"] = new(s => s.GivePartnerCardAsync(AceOfSpades), $"{Seat}/given-card", new GiveCardBody(AceOfSpades)),
    ["play a card"] = new(s => s.PlayCardAsync(AceOfSpades), $"{Seat}/cards", new CardRequest(AceOfSpades)),
    ["leave"] = new(s => s.LeaveAsync(), $"{Seat}/leave"),
    ["come back"] = new(s => s.ReturnToSeatAsync(), $"{Seat}/return"),
    ["give a seat to a bot"] = new(s => s.ReplaceWithBotAsync(3, BotLevel.Easy), $"{Seat}/replace-with-bot", new ReplaceWithBotRequest(3, BotLevel.Easy)),
  };

  private readonly FakeApi _api = new() { Game = new(Code, [new(Alice, "Alice", Team.NorthSouth, 0, false, 0)], false, []) };

  public static TheoryData<string> Names
  {
    get
    {
      var names = new TheoryData<string>();
      foreach (var name in Moves.Keys)
        names.Add(name);
      return names;
    }
  }

  [Theory]
  [MemberData(nameof(Names))]
  public async Task SendTheMoveAndReadTheTableAgain(string name)
  {
    var move = Moves[name];
    _api.Reply(HttpMethod.Post, move.Path, new { });
    var session = await SessionAsync(Alice);

    var sent = move.Send(session);
    await sent;

    Sent().Should().Equal($"POST {move.Path}", $"GET /api/games/{Code}?playerId={Alice}");
    _api.Requests[0].Body.Should().Be(move.Body is { } body ? JsonSerializer.Serialize(body, body.GetType(), JsonSerializerOptions.Web) : null);
    session.Error.Should().BeNull();
    TookIt(sent).Should().NotBeFalse();
  }

  [Theory]
  [MemberData(nameof(Names))]
  public async Task SayWhyTheMoveWasTurnedDownAndReadTheTableAgain(string name)
  {
    var move = Moves[name];
    _api.Reject(HttpMethod.Post, move.Path, "WrongStage");
    var session = await SessionAsync(Alice);

    var sent = move.Send(session);
    await sent;

    Sent().Should().Equal($"POST {move.Path}", $"GET /api/games/{Code}?playerId={Alice}");
    session.Error.Should().NotBeNull("the read that follows leaves the move's own error showing");
    TookIt(sent).Should().NotBeTrue();
  }

  [Theory]
  [MemberData(nameof(Names))]
  public async Task SendNothingForAViewerWithoutASeat(string name)
  {
    var session = await SessionAsync(playerId: null);

    var sent = Moves[name].Send(session);
    await sent;

    Sent().Should().BeEmpty();
    TookIt(sent).Should().NotBeTrue();
  }

  /// <summary>Whether the move says the server took it; null for a move that doesn't say.</summary>
  private static bool? TookIt(Task sent) => sent is Task<bool> { Result: var took } ? took : null;

  private IEnumerable<string> Sent() => _api.Requests.Select(r => $"{r.Method} {r.PathAndQuery}");

  /// <summary>A session showing the game as <paramref name="playerId"/>, with the calls that took forgotten.</summary>
  private async Task<GameSession> SessionAsync(int? playerId)
  {
    var session = new GameSession(new VisitClient(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") }));
    await session.LoadAsync(Code, playerId);
    _api.Requests.Clear();
    return session;
  }
}
