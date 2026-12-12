using Alba;
using Hoss.Domain;
using Hoss.Features.DealHand;
using Hoss.Features.JoinGame;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Features.SelectTrump;

namespace Hoss.WebTests.Harness;

/// <summary>Arrange helpers past the lobby, driving the real endpoints (tracked).</summary>
public static class TableApi
{
  /// <summary>
  /// Creates a game with Ann (NS, seat 0), Bob (EW, seat 1), Cid (NS, seat 2) and Dee (EW, seat 3), all
  /// ready. Bob deals first.
  /// </summary>
  public static async Task<(int GameId, JoinGameResponse Ann, JoinGameResponse Bob, JoinGameResponse Cid, JoinGameResponse Dee)>
    ReadyTableAsync(this IAlbaHost host)
  {
    var gameId = await host.CreateGameAsync();
    var ann = await host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    var bob = await host.JoinAsync(gameId, "Bob", Team.EastWest);
    var cid = await host.JoinAsync(gameId, "Cid", Team.NorthSouth);
    var dee = await host.JoinAsync(gameId, "Dee", Team.EastWest);
    foreach (var player in new[] { ann, bob, cid, dee })
      await host.SucceedAsync(s => s.Post.Url($"/api/games/{gameId}/players/{player.PlayerId}/ready"));
    return (gameId, ann, bob, cid, dee);
  }

  public static Task DealAsync(this IAlbaHost host, int gameId, int dealerId) =>
    host.SucceedAsync(s => s.Post.Json(new DealHand(new PlayerId(dealerId))).ToUrl($"/api/games/{gameId}/hands"));

  public static Task BidAsync(this IAlbaHost host, int gameId, int playerId, Bid bid) =>
    host.SucceedAsync(s => s.Post.Json(new BidRequest(bid)).ToUrl($"/api/games/{gameId}/players/{playerId}/bids"));

  public static Task SelectTrumpAsync(this IAlbaHost host, int gameId, int playerId, Suit trump) =>
    host.SucceedAsync(s => s.Post.Json(new TrumpRequest(trump)).ToUrl($"/api/games/{gameId}/players/{playerId}/trump"));

  /// <summary>Ready table, Bob deals, Cid bids One and the others pass: Cid (seat 2) names trump next.</summary>
  public static async Task<(int GameId, JoinGameResponse Ann, JoinGameResponse Bob, JoinGameResponse Cid, JoinGameResponse Dee)>
    BiddingWonByCidAsync(this IAlbaHost host)
  {
    var table = await host.ReadyTableAsync();
    await host.DealAsync(table.GameId, table.Bob.PlayerId);
    await host.BidAsync(table.GameId, table.Cid.PlayerId, Bid.One);
    await host.BidAsync(table.GameId, table.Dee.PlayerId, Bid.Pass);
    await host.BidAsync(table.GameId, table.Ann.PlayerId, Bid.Pass);
    await host.BidAsync(table.GameId, table.Bob.PlayerId, Bid.Pass);
    return table;
  }

  public static Task PlayCardAsync(this IAlbaHost host, int gameId, int playerId, Card card) =>
    host.SucceedAsync(s => s.Post.Json(new CardRequest(card)).ToUrl($"/api/games/{gameId}/players/{playerId}/cards"));

  private static Task SucceedAsync(this IAlbaHost host, Action<Scenario> configure) =>
    host.ExecuteAndWaitAsync(() => host.Scenario(s =>
    {
      configure(s);
      s.StatusCodeShouldBeOk();
    }));
}
