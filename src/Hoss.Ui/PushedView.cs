using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.Ui;

/// <summary>
/// What a seat sees after a <c>GameChanged</c> push, without reading the game again (issue 405,
/// docs/decisions/0011-apply-the-push.md). A push carries the public view, so nobody's cards: it stands in for the seat's
/// own read only while nothing private can have changed. It compares two views and keeps nothing;
/// <see cref="GameSession.OnPushAsync"/> asks it, and reads the game again when it answers none.
/// </summary>
public static class PushedView
{
  /// <summary>
  /// <paramref name="pushed"/> as <paramref name="playerId"/> sees it, with the cards they hold in
  /// <paramref name="shown"/>, or null when only their own read can tell.
  /// </summary>
  public static GameResponse? For(GameResponse shown, GameResponse pushed, int? playerId) =>
    StandsIn(shown, pushed, playerId)
      ? pushed with
      {
        Hand = shown.Hand,
        ReceivedCard = shown.ReceivedCard,
        LegalPlays = [],
        NextPlays = SameTrick(shown, pushed) ? shown.NextPlays : [],
        LegalBids = [],
        Advice = null,
        TraceParent = null,
      }
      : null;

  /// <summary>
  /// Whether <paramref name="pushed"/> can stand in for the seat's own read: same game and hand, the seat's card count
  /// and the partner ask unchanged, and not the seat's turn (only its own read carries LegalPlays, LegalBids and Advice),
  /// nor a trick just led that the seat has yet to play to (only its own read carries NextPlays; it holds for the trick).
  /// Never in the lobby, whose push carries no series (only a finished game's does), and never for the lone player or
  /// their partner until the view shown has the lone hand's first trick won: the partner's card changes the lone hand but
  /// not its count, so a missed push would leave the hand from before the swap.
  /// </summary>
  private static bool StandsIn(GameResponse shown, GameResponse pushed, int? playerId)
  {
    if (playerId is not { } me || shown.Players.FirstOrDefault(p => p.PlayerId == me) is not { } mine)
      return false;   // a spectator, or not seated yet: keep it simple and re-read
    var pushedMine = pushed.Players.FirstOrDefault(p => p.PlayerId == me);
    return pushedMine is { Left: false }
      && pushedMine.Seat == mine.Seat
      && pushedMine.Cards == shown.Hand.Count
      && SameHand(shown, pushed)
      && !NeedsItsOwnRead(shown, pushed, mine.Seat)
      && !MayHaveSwapped(shown, pushed, mine.Seat);
  }

  /// <summary>Whether both views show the same dealt hand, away from the lobby, with the partner ask as it was.</summary>
  private static bool SameHand(GameResponse shown, GameResponse pushed) =>
    shown.Stage != GameStage.Lobby && pushed.Stage != GameStage.Lobby
    && pushed.HandNumber == shown.HandNumber
    && pushed.PartnerAsk == shown.PartnerAsk;

  /// <summary>Whether <paramref name="seat"/> is to move, or a trick was just led that it has yet to play to.</summary>
  private static bool NeedsItsOwnRead(GameResponse shown, GameResponse pushed, int seat) =>
    pushed.CurrentSeat == seat || pushed.AskedSeats.Contains(seat)
    || !SameTrick(shown, pushed) && StillToPlay(pushed, seat);

  /// <summary>Whether <paramref name="seat"/> is in the lone hand and <paramref name="shown"/>, with no trick won yet, may be from before the swap.</summary>
  private static bool MayHaveSwapped(GameResponse shown, GameResponse pushed, int seat) =>
    (InTheLoneHand(shown, seat) || InTheLoneHand(pushed, seat)) && shown.TricksTaken is { NorthSouth: 0, EastWest: 0 };

  /// <summary>Whether both views show the same trick, already led in both (of the same hand: a card is led once in it).</summary>
  private static bool SameTrick(GameResponse shown, GameResponse pushed) =>
    shown.CurrentTrick?.Plays is [var led, ..] && pushed.CurrentTrick?.Plays is [var now, ..] && led == now;

  /// <summary>Whether a card is led in <paramref name="view"/> and <paramref name="seat"/>, playing this hand, has yet to play to the trick.</summary>
  private static bool StillToPlay(GameResponse view, int seat) =>
    view.CurrentTrick is { Plays.Count: > 0 } trick && view.SittingOut != seat && trick.Plays.All(p => p.Seat != seat);

  /// <summary>Whether <paramref name="seat"/> plays alone in <paramref name="view"/>'s hand, or sits out as the lone player's partner.</summary>
  private static bool InTheLoneHand(GameResponse view, int seat) => view.LoneSeat == seat || view.SittingOut == seat;
}
