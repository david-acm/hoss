using Hoss.Domain;
using Hoss.Features.GetGame;

namespace Hoss.UiTests.Harness;

/// <summary>
/// Stands in for the server's results in a scripted reply (docs/decisions/0010-server-sends-results.md): the server's
/// <c>GameView</c> fills <see cref="GameResponse.LegalPlays"/>, <see cref="GameResponse.LegalBids"/> and
/// <see cref="GameResponse.WinningSeat"/> from the rules; a reply a test writes by hand gets them the same way here, from
/// the same <c>Hoss.Shared</c> rules, unless the test stated them itself. The reply's hand is the viewer's and the app
/// uses the sets only on the viewer's move, so they are filled whoever the viewer is. The app never computes them.
/// </summary>
public static class Served
{
  public static GameResponse Results(GameResponse game) => game with
  {
    LegalPlays = game.LegalPlays.Count > 0 ? game.LegalPlays
      : game is { Stage: GameStage.Playing, Trump: { } trump, CurrentTrick: { } trick }
        ? Trumps.LegalPlays(game.Hand, trick.Plays.Count > 0 ? trick.Plays[0].Card : null, trump)
        : [],
    LegalBids = game.LegalBids.Count > 0 ? game.LegalBids
      : game.Stage == GameStage.Bidding && game.CurrentSeat is { } bidder
        ? BidRules.Legal(bidder == game.Dealer, game.Bids.Select(b => b.Bid))
        : [],
    WinningSeat = game.WinningSeat
      ?? (game is { Stage: GameStage.Playing, Trump: { } led, CurrentTrick.Plays.Count: > 0 }
        ? game.CurrentTrick.Plays[Trumps.WinningPlay([.. game.CurrentTrick.Plays.Select(p => p.Card)], led)].Seat
        : null),
  };
}
