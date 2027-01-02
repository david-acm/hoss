using Hoss.Domain;
using Hoss.Features.GetGame;
using static Hoss.Ui.FirstGame.FirstGameHand;

namespace Hoss.Ui.FirstGame;

/// <summary>A moment of the first game: a hand, and how many of its moves have been made (the deal, each bid, trump, each card).</summary>
/// <param name="Held">
/// The last bid, or a trick's last card, is down and nothing has been gathered yet: the server moves on at once, but the learner is
/// still being told what they see.
/// </param>
/// <param name="Take">Which way the hand goes, where the learner had a choice.</param>
public readonly record struct FirstGameMoment(int Hand, int Moves, bool Held = false, FirstGameTake Take = FirstGameTake.Written);

/// <summary>
/// The first game's table at any moment, as the server would send it to the learner's seat (<see cref="GameResponse"/>), so the
/// lesson is drawn by the table's own components. It only plays back <see cref="FirstGameHand"/>: no rule is applied here, and
/// <c>FirstGameShould</c> compares every moment with the server's own view of the same game (a held one is between two of them).
/// </summary>
public static class FirstGameTable
{
  /// <summary>The learner's player id: any seat's id is its number and one more.</summary>
  public const int Me = You + 1;

  public static int MovesTo(FirstGameHand hand, int trick) =>
    2 + hand.Bids.Count + hand.Tricks.Take(trick).Sum(t => t.Cards.Count);

  /// <summary>The table at <paramref name="moment"/>, with the learner under <paramref name="name"/>.</summary>
  public static GameResponse At(FirstGameMoment moment, string name)
  {
    var hand = Of(moment.Hand, moment.Take);
    var before = moment.Hand > 1 ? All[moment.Hand - 2] : null;
    if (moment.Moves == 0 && before is not null)
      return At(new(before.Number, MovesTo(before, before.Tricks.Count)), name);   // the last hand is over, the next not dealt
    var dealt = moment.Moves >= 1;
    var bids = hand.Bids.Take(moment.Moves - 1).ToList();
    var bidding = dealt && (bids.Count < hand.Bids.Count || moment.Held && moment.Moves == 1 + hand.Bids.Count);
    var bidder = bidding && bids.Count < hand.Bids.Count ? hand.Bids[bids.Count].Seat : (int?)null;
    var named = moment.Moves >= 2 + hand.Bids.Count;
    var played = Math.Max(0, moment.Moves - 2 - hand.Bids.Count);

    var taken = new List<FirstGameTrick>();
    foreach (var trick in hand.Tricks)
    {
      if (played < trick.Cards.Count || moment.Held && played == trick.Cards.Count)
        break;
      played -= trick.Cards.Count;
      taken.Add(trick);
    }
    var over = taken.Count == hand.Tricks.Count;
    var current = over || !named ? null : hand.Tricks[taken.Count];
    var player = current is not null && played < current.Cards.Count ? hand.SeatOf(current.Leader, played) : (int?)null;
    var gone = taken.SelectMany(t => t.Cards).Concat(current?.Cards.Take(played) ?? []).ToHashSet();
    var totals = over ? hand.Totals : before?.Totals ?? (0, 0);

    return new(GameId: 0,
      [.. Enumerable.Range(0, Seat.Count).Select(seat => new PlayerView(seat + 1, seat == You ? name : Names[seat], new Seat(seat).Team, seat, Ready: true,
        Cards: dealt && !over ? hand.Dealt[seat].Count(c => !gone.Contains(c)) : 0)
      {
        Tricks = over ? 0 : taken.Count(t => t.Winner == seat),
        Bot = seat == You ? null : BotLevel.Easy,
      })],
      EveryoneReady: true,
      Hand: dealt && !over ? [.. hand.Dealt[You].Where(c => !gone.Contains(c))] : [])
    {
      Stage = !dealt || over ? GameStage.ReadyToDeal : bidding ? GameStage.Bidding : named ? GameStage.Playing : GameStage.SelectingTrump,
      HandNumber = dealt ? hand.Number : hand.Number - 1,
      Dealer = over ? (hand.Dealer + 1) % Seat.Count : hand.Dealer,
      AskedSeats = bidder is { } asked ? [asked] : [],
      CurrentSeat = over ? (hand.Dealer + 1) % Seat.Count : !dealt ? hand.Dealer : bidding ? bidder : named ? player : hand.Bidder,
      Bids = over ? [] : [.. bids.Select(b => new BidView(b.Seat + 1, b.Seat, b.Bid))],
      WinningBid = dealt && !bidding && !over ? new BidView(hand.Bidder + 1, hand.Bidder, hand.Bid) : null,
      Scores = new(totals.Us, totals.Them),
      LoneSeat = hand.SittingOut is not null && dealt && !bidding && !over ? hand.Bidder : null,
      SittingOut = dealt && !bidding && !over ? hand.SittingOut : null,
      Trump = named && !over ? hand.Trump : null,
      CurrentTrick = current is null ? null : new(current.Leader, Plays(hand, current, played), WonBy: null),
      LastTrick = taken.LastOrDefault() is { } last ? new(last.Leader, Plays(hand, last, last.Cards.Count), last.Winner) : null,
      LastHand = over ? Result(hand) : null,
      TricksTaken = over ? new(0, 0) : Tricks(hand, taken.Count),
      WinningSeat = current is not null && played > 0 ? current.Best[played - 1] : null,
      LegalBids = bidder == You ? [hand.Bids[bids.Count].Bid] : [],
      LegalPlays = player == You ? [current!.Cards[played]] : [],
    };
  }

  /// <summary>The bot in <paramref name="seat"/>, by name (the learner's own seat has none here).</summary>
  public static string NameOf(int seat) => Names[seat];

  private static readonly string[] Names = ["Ada", "Cleo", "", "Bix"];

  private static IReadOnlyList<PlayView> Plays(FirstGameHand hand, FirstGameTrick trick, int count) =>
    [.. trick.Cards.Take(count).Select((card, i) => new PlayView(hand.SeatOf(trick.Leader, i), card))];

  private static TricksView Tricks(FirstGameHand hand, int count)
  {
    var ours = hand.Tricks.Take(count).Count(t => new Seat(t.Winner).Team == Team.NorthSouth);
    return new(ours, count - ours);
  }

  private static HandResultView Result(FirstGameHand hand) => new(hand.Number, new(hand.Bidder + 1, hand.Bidder, hand.Bid),
    new Seat(hand.Bidder).Team, hand.Trump, hand.SittingOut is null ? null : hand.Bidder, hand.Points, Tricks(hand, hand.Tricks.Count));
}
