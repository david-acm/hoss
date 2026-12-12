using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.UiTests.Harness;

/// <summary>
/// Game replies for the table screens, as the API would send them. The viewer is Ana (player 1, seat 0,
/// NorthSouth) unless a test says otherwise: Ben sits on her left (seat 1), her partner Cy across (seat 2),
/// Dee on her right (seat 3). Each builder states the whole reply; there are no game rules here.
/// </summary>
public static class Tables
{
  public const int Code = 4827;

  public static IReadOnlyList<PlayerView> Four { get; } =
  [
    new(1, "Ana", Team.NorthSouth, 0, Ready: true, Cards: 5),
    new(2, "Ben", Team.EastWest, 1, Ready: true, Cards: 5),
    new(3, "Cy", Team.NorthSouth, 2, Ready: true, Cards: 5),
    new(4, "Dee", Team.EastWest, 3, Ready: true, Cards: 5),
  ];

  public static IReadOnlyList<Card> Cards(params string[] cards) => [.. cards.Select(Card.Parse)];

  public static GameResponse Dealt(GameStage stage, int dealer = 3, int? current = null, params string[] hand) =>
    new(Code, Four, EveryoneReady: true, Cards(hand))
    {
      Stage = stage,
      HandNumber = stage == GameStage.ReadyToDeal ? 0 : 1,
      Dealer = dealer,
      CurrentSeat = current ?? dealer,
    };

  /// <summary>
  /// The mock-up's moment: hearts are trump, Ben led Q♠, Cy played 9♠, Dee A♠, and it is Ana's turn
  /// holding J♥ J♦ A♥ K♠ 10♠ (so K♠ and 10♠ follow; J♦ is the left bar, a heart). Ana bid 4, Them took one.
  /// </summary>
  public static GameResponse AnasTurnToFollowSpades() => Playing(
    hand: ["JH", "JD", "AH", "KS", "10S"],
    current: 0, leader: 1, plays: [(1, "QS"), (2, "9S"), (3, "AS")]);

  /// <summary>
  /// The Hoss swap: Ana (seat 0) went Hoss with spades trump, Cy (seat 2) sits out. Before the ask it is
  /// Ana's move; once she asked (and discarded, so she holds five) it is Cy's. The hand is the viewer's.
  /// </summary>
  public static GameResponse HossSwap(string[] hand, PartnerAsk? ask = null, Bid bid = Bid.Hoss) =>
    new(Code, [.. Four.Select(p => p with { Cards = p.Seat == 0 && ask is { Request: not PartnerCardRequest.Skip } ? 5 : 6 })],
      EveryoneReady: true, Cards(hand))
    {
      Stage = GameStage.Exchanging,
      HandNumber = 4,
      Dealer = 3,
      CurrentSeat = ask is null ? 0 : 2,
      Trump = Suit.Spades,
      Scores = new ScoresView(NorthSouth: 18, EastWest: 24),
      Bids = [new(1, 0, bid)],
      WinningBid = new BidView(1, 0, bid),
      LoneSeat = 0,
      SittingOut = 2,
      PartnerAsk = ask,
    };

  public static GameResponse Playing(string[] hand, int current, int leader, (int Seat, string Card)[] plays,
    Suit trump = Suit.Hearts, TrickView? last = null) =>
    new(Code, Four, EveryoneReady: true, Cards(hand))
    {
      Stage = GameStage.Playing,
      HandNumber = 9,
      Dealer = 3,
      CurrentSeat = current,
      Trump = trump,
      Scores = new ScoresView(NorthSouth: 18, EastWest: 24),
      Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass), new(4, 3, Bid.Three), new(1, 0, Bid.Four)],
      WinningBid = new BidView(1, 0, Bid.Four),
      CurrentTrick = new TrickView(leader, [.. plays.Select(p => new PlayView(p.Seat, Card.Parse(p.Card)))], WonBy: null),
      LastTrick = last ?? new TrickView(1, [new(1, Card.Parse("AC")), new(2, Card.Parse("10C")), new(3, Card.Parse("KC")), new(0, Card.Parse("9C"))], WonBy: 1),
      TricksTaken = new TricksView(NorthSouth: 0, EastWest: 1),
    };
}
