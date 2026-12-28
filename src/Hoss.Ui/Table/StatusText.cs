using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Text;

namespace Hoss.Ui.Table;

/// <summary>
/// The words above the hand, as one viewer reads them: what to do on their move, else whom the table waits for, and who
/// is winning. Whose move it is stays with the <see cref="TableView"/>.
/// </summary>
public sealed class StatusText(TableView view)
{
  private GameResponse Game => view.Game;

  private TableWords W => view.W;

  /// <summary>
  /// The one line above the hand: on your move exactly what to do ("YOUR BID", "PICK A CARD TO PLAY"), otherwise
  /// whom the table waits for ("Waiting for Dee to bid").
  /// </summary>
  public string Line => view.Stage switch
  {
    GameStage.Lobby => W.WaitingForPlayers,
    GameStage.Finished => Game.Winner == view.Us ? W.WeWonTheGame : W.TheyWonTheGame,
    _ when view.IsAway => view.At(view.MySeat) is { Bot: not null } standIn ? W.YouLeftBotPlays(standIn.Name.ToUpperInvariant()) : W.YouLeft,
    _ when view.IsMyMove => YourMove,
    _ when view.ToMove.Where(view.Waits).Cast<int?>().FirstOrDefault() is { } seat => W.SeatLeft(view.NameOf(seat).ToUpperInvariant()),
    GameStage.Playing when view.Seated && view.IsSittingOut(view.MySeat) => W.YouSitOut,
    _ => WaitingFor,
  };

  /// <summary>The second, smaller line: who is winning the trick in progress, else what the move needs ("Beat 3", "Follow ♠").</summary>
  public string? Detail => view.Stage switch
  {
    GameStage.Playing when Winning is { } winning => winning,
    GameStage.Playing when view.IsMyTurn => view.FollowHint,
    GameStage.Bidding when view.IsMyBid => view.HighBid switch
    {
      { Bid: Bid.Hoss or Bid.DoubleHoss } alone => view.IsUs(alone.Seat) ? W.TakeOverOrPass : W.OvercallOrPass,
      { } high => W.Beat((int)high.Bid),
      _ when view.IsDealer && Game.Bids.Count > 0 => W.EveryonePassed,
      _ => null,
    },
    _ => null,
  };

  private string YourMove => view.Stage switch
  {
    GameStage.Bidding => W.YourBid,
    GameStage.SelectingTrump => W.NameTrump,
    GameStage.Exchanging => view.IsAskingPartner ? W.PickToGiveUp : W.GiveACardTo(view.LoneName),
    GameStage.Playing => W.PickToPlay,
    _ => Game.LastHand is null ? W.Deal : W.NextHand,
  };

  private string WaitingFor => (view.Stage == GameStage.ReadyToDeal ? Game.Dealer : Game.CurrentSeat, view.Stage) switch
  {
    (_, GameStage.Bidding) when view.ToMove.Count > 2 => W.WaitingForEveryone,
    (_, GameStage.Bidding) when view.ToMove is [var one, var other] => W.WaitingForBoth(view.NameOf(one), view.NameOf(other)),
    ({ } seat, GameStage.Bidding or GameStage.SelectingTrump or GameStage.Exchanging or GameStage.Playing or GameStage.ReadyToDeal) =>
      W.WaitingFor(view.NameOf(seat), view.Stage),
    _ => "",
  };

  /// <summary>"Your team is winning this trick" when you or your partner hold it, else "Dee is winning with A♠".</summary>
  private string? Winning => view.WinningSeat is not { } seat ? null
    : view.Seated && view.IsUs(seat) ? W.TeamWinning
    : view.CurrentPlays.FirstOrDefault(p => p.Seat == seat) is { } play ? W.Winning(view.NameOf(seat), CardText.Short(play.Card)) : null;
}
