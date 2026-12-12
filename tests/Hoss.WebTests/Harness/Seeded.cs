using Hoss.Domain;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Harness;

/// <summary>
/// Arranges a game by appending its events straight to the store (the Inline snapshot follows), for the
/// moments the endpoints would take a whole game to reach. Only for arranging: the slice under test is
/// always driven through its endpoint. The table is Ann (NS, seat 0, id 1), Bob (EW, 1, id 2),
/// Cid (NS, 2, id 3) and Dee (EW, 3, id 4); Bob deals the first hand.
/// </summary>
public static class Seeded
{
  public static readonly PlayerId Ann = new(1), Bob = new(2), Cid = new(3), Dee = new(4);

  public static async Task<int> SeedGameAsync(this IAlbaHost host, int gameId, IEnumerable<object> events)
  {
    await using var session = host.Services.GetRequiredService<IDocumentStore>().LightweightSession();
    session.Events.StartStream<HossGame>(GameId.StreamKeyFor(gameId), [new V1.GameCreated(new GameId(gameId)), .. events]);
    await session.SaveChangesAsync();
    return gameId;
  }

  /// <summary>Four seated and ready; hand 1 dealt (the unshuffled deck, four cards apart).</summary>
  public static object[] Dealt { get; } =
  [
    new V1.PlayerJoined(Ann, "Ann", Team.NorthSouth, new Seat(0)),
    new V1.PlayerJoined(Bob, "Bob", Team.EastWest, new Seat(1)),
    new V1.PlayerJoined(Cid, "Cid", Team.NorthSouth, new Seat(2)),
    new V1.PlayerJoined(Dee, "Dee", Team.EastWest, new Seat(3)),
    new V1.PlayerReady(Ann), new V1.PlayerReady(Bob), new V1.PlayerReady(Cid), new V1.PlayerReady(Dee),
    new V1.HandDealt(1, new Seat(1), Seat.All.ToDictionary(s => s, IReadOnlyList<Card> (s) => [.. Deck.All.Where((_, i) => i % Seat.Count == s.Number)])),
  ];

  /// <summary>Hand 1: Cid (NS) wins the bid with One, names Spades and is set for −1 before a trick is played.</summary>
  public static object[] FirstHandSet { get; } =
  [
    .. Dealt, new V1.BiddingWon(Cid, Bid.One), new V1.TrumpSelected(Cid, Suit.Spades),
    new V1.HandScored(Team.NorthSouth, -1, new GameScore(-1, 0)),
  ];

  /// <summary>Hand 1 again, but scored as North-South reaching 31: the game is over.</summary>
  public static object[] Won { get; } =
  [
    .. Dealt, new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)), new V1.TrumpSelected(Ann, Suit.Spades),
    new V1.PartnerCardAsked(Ann, PartnerCardRequest.Skip, null),
    new V1.HandScored(Team.NorthSouth, 12, new GameScore(31, 4)), new V1.GameWon(Team.NorthSouth),
  ];
}
