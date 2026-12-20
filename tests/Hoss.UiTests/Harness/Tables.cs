using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.UiTests.Harness;

/// <summary>
/// Game replies for the table screens, as the API would send them. The viewer is Ana (player 1, seat 0,
/// NorthSouth) unless a test says otherwise: Ben sits on her left (seat 1), her partner Cy across (seat 2),
/// Dee on her right (seat 3). Each builder states the whole reply; the server's results (legal plays and bids, the
/// winning seat) come from <see cref="Served"/>, standing in for the server's <c>GameView</c>.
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
    Suit trump = Suit.Hearts, TrickView? last = null) => Served.Results(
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
    });

  /// <summary>
  /// Hand 9 was just scored: <paramref name="bidder"/> won the bid with <paramref name="bid"/>, their team
  /// took <paramref name="taken"/> tricks and scored <paramref name="points"/>; the totals are
  /// <paramref name="northSouth"/> / <paramref name="eastWest"/>. Dee (seat 3) deals next unless a test says otherwise.
  /// </summary>
  public static GameResponse Scored(int bidder = 0, Bid bid = Bid.Four, int taken = 5, int points = 5,
    int northSouth = 23, int eastWest = 24, int dealer = 3, int? lone = null, int played = 6)
  {
    var team = new Seat(bidder).Team;
    var tricks = team == Team.NorthSouth ? new TricksView(taken, played - taken) : new TricksView(played - taken, taken);
    return new(Code, Four, EveryoneReady: true, Hand: [])
    {
      Stage = GameStage.ReadyToDeal,
      HandNumber = 9,
      Dealer = dealer,
      CurrentSeat = dealer,
      Scores = new ScoresView(northSouth, eastWest),
      LastHand = new HandResultView(9, new BidView(bidder + 1, bidder, bid), team, Suit.Hearts, lone, points, tricks),
    };
  }

  /// <summary>
  /// <see cref="Scored"/> with the hand's deal to look back at (SEE THE HANDS): Cy (seat 2) dealt hand 9, hearts trump.
  /// With <paramref name="lone"/> the bid was a Hoss by that seat.
  /// </summary>
  public static GameResponse SeeTheHands(int? lone = null) =>
    Scored(bidder: lone ?? 0, bid: lone is null ? Bid.Four : Bid.Hoss, lone: lone) with
    {
      LastDeal = new DealView(9, Dealer: 2,
      [
        new SeatCardsView(0, Cards("JH", "JD", "AH", "9S", "QC", "10D")),
        new SeatCardsView(1, Cards("KH", "QH", "10H", "9H", "AS", "KS")),
        new SeatCardsView(2, Cards("AC", "KC", "JC", "10C", "9C", "QS")),
        new SeatCardsView(3, Cards("AD", "KD", "QD", "9D", "JS", "10S")),
      ]),
    };

  /// <summary>
  /// The ten hands of the North-South win, as the mock-up shows them: Ana (seat 0), Cy (2) for North-South,
  /// Ben (1), Dee (3) for East-West; the deal moves one seat a hand from Ben. It ends 35 to 24 with Ana's Hoss.
  /// </summary>
  public static IReadOnlyList<HandHistoryView> NorthSouthWinHistory { get; } =
  [
    Hand(1, bidder: 2, Bid.Two, tricks: 4, points: 4, 4, 0),
    Hand(2, bidder: 1, Bid.Three, tricks: 4, points: 4, 4, 4),
    Hand(3, bidder: 0, Bid.Three, tricks: 2, points: -3, 1, 4),
    Hand(4, bidder: 3, Bid.Four, tricks: 4, points: 4, 1, 8),
    Hand(5, bidder: 0, Bid.Hoss, tricks: 6, points: 12, 13, 8),
    Hand(6, bidder: 1, Bid.Hoss, tricks: 6, points: 12, 13, 20),
    Hand(7, bidder: 2, Bid.Five, tricks: 5, points: 5, 18, 20),
    Hand(8, bidder: 3, Bid.Four, tricks: 4, points: 4, 18, 24),
    Hand(9, bidder: 0, Bid.Four, tricks: 5, points: 5, 23, 24),
    Hand(10, bidder: 0, Bid.Hoss, tricks: 6, points: 12, 35, 24),
  ];

  public static HandHistoryView Hand(int number, int bidder, Bid bid, int tricks, int points, int northSouth, int eastWest)
  {
    var team = new Seat(bidder).Team;
    return new(number, Dealer: number % 4, bidder, team, bid, tricks,
      team == Team.NorthSouth ? points : 0, team == Team.EastWest ? points : 0, new ScoresView(northSouth, eastWest));
  }

  /// <summary>The game is over after hand 10: the winner's Hoss (Ana's, or Ben's for East-West) took all six for +12.</summary>
  public static GameResponse Won(Team winner = Team.NorthSouth)
  {
    var lone = winner == Team.NorthSouth ? 0 : 1;
    var game = Scored(bidder: lone, bid: Bid.Hoss, taken: 6, points: 12, lone: lone,
      northSouth: winner == Team.NorthSouth ? 35 : 18, eastWest: winner == Team.NorthSouth ? 24 : 36);
    return game with
    {
      Stage = GameStage.Finished,
      HandNumber = 10,
      CurrentSeat = null,
      Winner = winner,
      LastHand = game.LastHand! with { HandNumber = 10 },
      History = winner == Team.NorthSouth ? NorthSouthWinHistory : [],
    };
  }
}
