using Hoss.Domain;
using static Hoss.Domain.HossEvents;

namespace Hoss.Features.PlayCard;

public static class PlayCardDecider
{
  /// <summary>
  /// The seat to play next plays a card it holds, following the led effective suit if it can (rule 7).
  /// A complete trick goes to its highest card, whose seat leads next. After the sixth trick — or as soon
  /// as the bidding team is set, the remaining cards unplayed (decision 12) — only the bidding team scores
  /// (rules 1–3, 5) and the game ends at 31 or more (rule 9); otherwise the deal moves on (HandScored
  /// applies <see cref="HossGame.NextHand"/>).
  /// </summary>
  public static IReadOnlyList<object> Decide(PlayCard command, HossGame state)
  {
    var player = state.Player(command.PlayerId);
    if (player is null)
      return [new PlayerNotInGame(command.PlayerId)];

    if (Seating.Refuse(player) is { } waiting)
      return [waiting];

    if (state.Stage != GameStage.Playing)
      return [new WrongStage(GameStage.Playing, state.Stage)];

    var trick = state.CurrentTrick!;
    var next = trick.NextToPlay!.Value;
    if (player.Seat != next)
      return [new NotYourTurn(command.PlayerId, next)];

    var hand = state.Hands[player.Seat];
    if (!hand.Contains(command.Card))
      return [new CardNotInHand(command.PlayerId, command.Card)];

    if (!trick.IsLegal(command.Card, hand))
      return [new MustFollowSuit(command.PlayerId, command.Card, Trumps.EffectiveSuit(trick.Led!, trick.Trump))];

    List<object> events = [new V1.CardPlayed(command.PlayerId, command.Card)];
    trick = trick.With(player.Seat, command.Card);
    if (!trick.IsComplete)
      return events;

    events.Add(new V1.TrickWon(trick.Winner.Seat));
    var after = HossGame.Fold(state, events);
    var bid = after.WinningBid!;
    var taken = after.TricksWonBy(bid.Seat.Team);
    if (!HandScore.IsOver((int)bid.Bid, after.TricksTaken.Count, taken))
      return events;

    var score = HandScore.For(bid.Seat.Team, (int)bid.Bid, taken);
    var totals = after.Scores.Add(score);
    events.Add(new V1.HandScored(score.BiddingTeam, score.Points, totals));
    if (totals.Winner is { } winner)
      events.Add(new V1.GameWon(winner));
    return events;
  }
}
