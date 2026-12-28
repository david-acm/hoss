using Hoss.Domain;

namespace Hoss.Features.GetGame;

/// <summary>
/// The redaction: the only way a <see cref="HossGame"/> leaves the server. The viewer sees their own cards
/// and, for every seat, only how many cards it holds. No viewer (a spectator, or the SignalR push) or a
/// viewer who is not seated sees no cards at all. The card a partner gives in a Hoss exchange is shown
/// only to the lone player (in their hand) and to the partner who gave it; a discard is never shown. A player who
/// left sees no cards until they come back (a stand-in bot may be playing them).
/// </summary>
public static class GameView
{
  /// <summary>
  /// Tonight's series for <paramref name="game"/>, given the games before it in its rematch chain (oldest first): its
  /// number and each team's wins (finished games only, this one included). Null when it is the first game.
  /// </summary>
  public static SeriesView? SeriesOf(IReadOnlyList<HossGame> earlier, HossGame game)
  {
    if (earlier.Count == 0)
      return null;
    var winners = earlier.Append(game).Select(g => g.Winner).ToList();
    return new SeriesView(earlier.Count + 1, winners.Count(w => w == Team.NorthSouth), winners.Count(w => w == Team.EastWest));
  }

  public static GameResponse For(HossGame game, PlayerId? viewer, SeriesView? series = null) => new(
    game.GameId.Value,
    [.. game.Players.Select(p => new PlayerView(p.Id.Value, p.DisplayName, p.Team, p.Seat.Number, p.Ready, HandOf(game, p.Seat).Count)
      { Tricks = game.TricksWonBy(p.Seat), Bot = p.Bot, Left = p.Left })],
    game.EveryoneReady,
    viewer is { } id && game.Player(id) is { Left: false } player ? HandOf(game, player.Seat) : [])
  {
    Version = game.Version,
    Stage = game.Stage,
    HandNumber = game.HandNumber,
    Dealer = game.Dealer?.Number,
    CurrentSeat = (MoverOf(game, viewer, GameStage.Bidding)?.Seat ?? game.CurrentSeat)?.Number,
    AskedSeats = game.Stage == GameStage.Bidding ? [.. game.ToMove.Select(seat => seat.Number)] : [],
    AnswerSeconds = game.AnswerSeconds,
    Bids = [.. game.Bids.Select(ToView)],
    WinningBid = game.WinningBid is { } won ? ToView(won) : null,
    Scores = new ScoresView(game.Scores.NorthSouth, game.Scores.EastWest),
    LoneSeat = game.LoneSeat?.Number,
    SittingOut = game.SittingOut?.Number,
    Trump = game.Trump,
    CurrentTrick = game.TrickLeader is { } leader ? new TrickView(leader.Number, [.. game.TrickPlays.Select(ToView)], WonBy: null) : null,
    LastTrick = game.LastTrick is { } last ? ToView(last) : null,
    LastHand = game.LastHand is { } hand ? ToView(hand) : null,
    PartnerAsk = game.PartnerAsk,
    ReceivedCard = viewer is { } v && game.Player(v) is { Left: false, Seat: var seat } && (seat == game.LoneSeat || seat == game.SittingOut)
      ? game.ReceivedCard
      : null,
    TricksTaken = new TricksView(game.TricksWonBy(Team.NorthSouth), game.TricksWonBy(Team.EastWest)),
    Winner = game.Winner,
    RematchGameId = game.RematchGameId?.Value,
    History = [.. game.History.Select(ToView)],
    Series = series,
    LastDeal = game.LastDeal is { } deal ? ToView(deal) : null,
    LegalPlays = MoverOf(game, viewer, GameStage.Playing) is { } playing && game.CurrentTrick is { } trick
      ? trick.LegalPlays(HandOf(game, playing.Seat))
      : [],
    NextPlays = StillToPlay(game, viewer) is { } waiting && game.CurrentTrick is { Led: not null } led
      ? led.LegalPlays(HandOf(game, waiting.Seat))
      : [],
    LegalBids = MoverOf(game, viewer, GameStage.Bidding) is { } bidder
      ? BidRules.Legal(bidder.Seat == game.Dealer, game.Bids.Select(b => b.Bid))
      : [],
    WinningSeat = game is { Stage: GameStage.Playing, Trump: { } trump, TrickPlays.Count: > 0 }
      ? game.TrickPlays[Trumps.WinningPlay([.. game.TrickPlays.Select(p => p.Card)], trump)].Seat.Number
      : null,
  };

  /// <summary>The viewer, when the game is at <paramref name="stage"/> and the move is theirs (seated, not away): only they get its legal options.</summary>
  private static SeatedPlayer? MoverOf(HossGame game, PlayerId? viewer, GameStage stage) =>
    viewer is { } id && game.Stage == stage && game.Player(id) is { Left: false } player && game.ToMove.Contains(player.Seat) ? player : null;

  /// <summary>
  /// The viewer, when they are seated, play this hand and have yet to play to the trick in progress, but it is someone
  /// else's move: only they are told what the suit led will leave them.
  /// </summary>
  private static SeatedPlayer? StillToPlay(HossGame game, PlayerId? viewer) =>
    viewer is { } id && game.Stage == GameStage.Playing && game.Player(id) is { Left: false } player
      && player.Seat != game.CurrentSeat && player.Seat != game.SittingOut && game.TrickPlays.All(p => p.Seat != player.Seat) ? player : null;

  // A scored hand only (HossGame keeps nothing else here): every seat, and the swap without the discard.
  private static DealView ToView(DealtHand deal) => new(deal.HandNumber, deal.Dealer.Number,
    [.. deal.Hands.OrderBy(h => h.Key.Number).Select(h => new SeatCardsView(h.Key.Number, h.Value))])
  {
    Swap = deal is { LoneSeat: { } lone, SittingOut: { } partner, Ask: { } ask } ? new SwapView(lone.Number, partner.Number, ask, deal.Given) : null,
  };

  private static PlayView ToView(Play play) => new(play.Seat.Number, play.Card);

  private static TrickView ToView(TakenTrick trick) => new(trick.Leader.Number, [.. trick.Plays.Select(ToView)], trick.Winner.Number);

  private static HandResultView ToView(HandResult hand) => new(hand.HandNumber, ToView(hand.WinningBid), hand.BiddingTeam, hand.Trump,
    hand.LoneSeat?.Number, hand.Points, new TricksView(hand.NorthSouthTricks, hand.EastWestTricks));

  private static HandHistoryView ToView(ScoredHand hand) => new(hand.HandNumber, hand.Dealer.Number, hand.WinningBid.Seat.Number,
    hand.BiddingTeam, hand.WinningBid.Bid, hand.BidderTricks, hand.NorthSouthPoints, hand.EastWestPoints,
    new ScoresView(hand.Totals.NorthSouth, hand.Totals.EastWest));

  private static BidView ToView(PlacedBid bid) => new(bid.PlayerId.Value, bid.Seat.Number, bid.Bid);

  private static IReadOnlyList<Card> HandOf(HossGame game, Seat seat) =>
    game.Hands.TryGetValue(seat, out var cards) ? cards : [];
}
