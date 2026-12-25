using Hoss.Domain;
using Hoss.Features;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Wolverine;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// A game arranged at an exact moment (#93): its events appended straight to the store, as <see cref="Seeded"/> does for
/// the slice tests, so a race can be set up on a known card, trick or seat change without playing a shuffled game to it.
/// The table is Ann (NS, seat 0, id 1), Bob (EW, 1, id 2), Cid (NS, 2, id 3) and Dee (EW, 3, id 4); each is a person (with
/// a seat token, as <c>JoinGame</c> gives one) or an Easy bot. Only the arrange is written this way: every move the
/// experiment races goes through the real endpoints and bot handlers.
/// </summary>
public sealed class ChaosTable
{
  public const int Code = 424242;

  public static readonly PlayerId Ann = new(1), Bob = new(2), Cid = new(3), Dee = new(4);

  private static readonly (PlayerId Id, string Name, Team Team)[] Everyone =
    [(Ann, "Ann", Team.NorthSouth), (Bob, "Bob", Team.EastWest), (Cid, "Cid", Team.NorthSouth), (Dee, "Dee", Team.EastWest)];

  private readonly Dictionary<PlayerId, string> _tokens;

  private ChaosTable(Dictionary<PlayerId, string> tokens) => _tokens = tokens;

  public int GameId => Code;

  /// <summary>The seat token the person in <paramref name="player"/>'s seat was given when they sat down.</summary>
  public string TokenFor(PlayerId player) => _tokens[player];

  /// <summary>
  /// Seats the four (<paramref name="bots"/> as Easy bots, the rest as people, all ready), then appends
  /// <paramref name="play"/>. Nothing is published: <see cref="KickAsync"/> wakes the bot driver as a committed command would.
  /// </summary>
  public static async Task<ChaosTable> StageAsync(IDocumentStore store, PlayerId[] bots, params object[] play)
  {
    var tokens = Everyone.Where(p => !bots.Contains(p.Id)).ToDictionary(p => p.Id, _ => SeatToken.New());
    object[] seating =
    [
      .. Everyone.Select(object (p) => bots.Contains(p.Id)
        ? new V1.BotSeated(p.Id, p.Name, p.Team, new Seat(p.Id.Value - 1), BotLevel.Easy)
        : new V2.PlayerJoinedV2(p.Id, p.Name, p.Team, new Seat(p.Id.Value - 1), SeatToken.Hash(tokens[p.Id]))),
      .. tokens.Keys.Select(id => new V1.PlayerReady(id)),
    ];

    await using var session = store.LightweightSession();
    session.Events.StartStream<HossGame>(Hoss.Domain.GameId.StreamKeyFor(Code), [new V1.GameCreated(new GameId(Code)), .. seating, .. play]);
    await session.SaveChangesAsync();
    return new ChaosTable(tokens);
  }

  /// <summary>A <see cref="GameChanged"/> for the game, as a committed command cascades: the push and the bot driver run.</summary>
  public static Task KickAsync(Alba.IAlbaHost host, int gameId) => host.MessageBus().PublishAsync(new GameChanged(gameId)).AsTask();

  // --- Hands ---

  private static IReadOnlyList<Card> Cards(string cards) => [.. cards.Split(' ').Select(Card.Parse)];

  /// <summary>The unshuffled deck dealt one at a time from seat 2 (as <c>Hoss.Tests.Table.FirstHands</c>).</summary>
  public static IReadOnlyDictionary<Seat, IReadOnlyList<Card>> Hands { get; } = new Dictionary<Seat, IReadOnlyList<Card>>
  {
    [new Seat(0)] = Cards("JC 9D KD JH 9S KS"),
    [new Seat(1)] = Cards("QC 10D AD QH 10S AS"),
    [new Seat(2)] = Cards("9C KC JD 9H KH JS"),
    [new Seat(3)] = Cards("10C AC QD 10H AH QS"),
  };

  public static V1.CardPlayed Played(PlayerId player, string card) => new(player, Card.Parse(card));

  /// <summary>
  /// <see cref="Hands"/> with Spades trump and Cid leading, trick by trick: North-South takes 1, 3 and 4 (Cid, Ann, Ann),
  /// East-West 2, 5 and 6 (Dee, Bob, Bob).
  /// </summary>
  public static IReadOnlyList<(V1.CardPlayed[] Plays, Seat Winner)> SpadesHand { get; } =
  [
    ([Played(Cid, "JS"), Played(Dee, "QS"), Played(Ann, "9S"), Played(Bob, "10S")], new Seat(2)),
    ([Played(Cid, "KH"), Played(Dee, "AH"), Played(Ann, "JH"), Played(Bob, "QH")], new Seat(3)),
    ([Played(Dee, "AC"), Played(Ann, "KS"), Played(Bob, "QC"), Played(Cid, "9C")], new Seat(0)),
    ([Played(Ann, "JC"), Played(Bob, "AS"), Played(Cid, "KC"), Played(Dee, "QD")], new Seat(0)),
    ([Played(Ann, "KD"), Played(Bob, "AD"), Played(Cid, "JD"), Played(Dee, "10C")], new Seat(1)),
    ([Played(Bob, "10D"), Played(Cid, "9H"), Played(Dee, "10H"), Played(Ann, "9D")], new Seat(1)),
  ];

  /// <summary>The first <paramref name="tricks"/> whole tricks of <see cref="SpadesHand"/>, then <paramref name="plays"/> cards of the next.</summary>
  public static object[] SpadesTricks(int tricks, int plays = 0) =>
  [
    .. SpadesHand.Take(tricks).SelectMany(t => t.Plays.Cast<object>().Append(new V1.TrickWon(t.Winner))),
    .. plays > 0 ? SpadesHand[tricks].Plays.Take(plays) : [],
  ];

  /// <summary>Hand 1 dealt by Bob; Cid bids One over three passes and names Spades: Cid leads the first trick.</summary>
  public static object[] CidPlaysSpades { get; } =
  [
    new V1.HandDealt(1, new Seat(1), Hands),
    new V1.BidPlaced(Cid, Bid.One), new V1.BidPlaced(Dee, Bid.Pass), new V1.BidPlaced(Ann, Bid.Pass), new V1.BidPlaced(Bob, Bid.Pass),
    new V1.BiddingWon(Cid, Bid.One), new V1.TrumpSelected(Cid, Suit.Spades),
  ];

  /// <summary>
  /// Hand 2 (dealt by Cid), the same cards and bidding: North-South reached 28 in hand 1 (the totals are arranged, as
  /// <see cref="Seeded.Won"/> arranges them), so their three tricks here take them to 31 and the game.
  /// </summary>
  public static object[] SecondHandToGame { get; } =
  [
    .. CidPlaysSpades, .. SpadesTricks(6), new V1.HandScored(Team.NorthSouth, 3, new GameScore(28, 0)),
    new V1.HandDealt(2, new Seat(2), Hands),
    new V1.BidPlaced(Dee, Bid.Pass), new V1.BidPlaced(Ann, Bid.Pass), new V1.BidPlaced(Bob, Bid.Pass), new V1.BidPlaced(Cid, Bid.One),
    new V1.BiddingWon(Cid, Bid.One), new V1.TrumpSelected(Cid, Suit.Spades),
  ];

  /// <summary>Hand 1: Ann hosses over two passes, nobody overcalls, she names Spades and skips the swap. Cid sits out; Ann leads.</summary>
  public static object[] AnnAloneInSpades { get; } =
  [
    new V1.HandDealt(1, new Seat(1), Hands),
    new V1.BidPlaced(Cid, Bid.Pass), new V1.BidPlaced(Dee, Bid.Pass), new V1.BidPlaced(Ann, Bid.Hoss), new V1.BidPlaced(Bob, Bid.Pass), new V1.BidPlaced(Dee, Bid.Pass),
    new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)), new V1.TrumpSelected(Ann, Suit.Spades),
    new V1.PartnerCardAsked(Ann, PartnerCardRequest.Skip, null),
  ];

  /// <summary>Hand 1 played out (<see cref="SpadesHand"/>) and scored with North-South at 31: the game is won.</summary>
  public static object[] Won { get; } =
  [
    .. CidPlaysSpades, .. SpadesTricks(6),
    new V1.HandScored(Team.NorthSouth, 3, new GameScore(31, 0)), new V1.GameWon(Team.NorthSouth),
  ];

  public static V1.PlayerLeft Left(PlayerId player) => new(player, new Seat(player.Value - 1));

  public static V1.BotTookSeat StandIn(PlayerId seatOf, PlayerId by) => new(new Seat(seatOf.Value - 1), "Robo", BotLevel.Easy, by);
}
