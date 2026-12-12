using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.GetGame;
using Hoss.Features.PlayCard;
using Hoss.WebTests.Harness;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

/// <summary>
/// A whole hand through the real endpoints: the deal is seeded (<see cref="AppFixture.ShuffleSeed"/>), and
/// every player plays the first card the engine allows, so the hand plays out the same on every run.
/// </summary>
public class FullHandShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Score_the_hand_after_six_tricks_and_let_the_next_dealer_deal()
  {
    var table = await Host.BiddingWonByCidAsync();                       // Cid (NS, seat 2) bid One
    await Host.SelectTrumpAsync(table.GameId, table.Cid.PlayerId, Suit.Hearts);

    ITrackedSession? lastPlay = null;
    for (var i = 0; i < Deck.Size; i++)
    {
      var game = (await SnapshotOf(table.GameId))!;
      var seat = game.CurrentSeat!.Value;
      var card = game.CurrentTrick!.LegalPlays(game.Hands[seat])[0];
      var player = game.Players.Single(p => p.Seat == seat).Id.Value;
      if (i < Deck.Size - 1)
        await Host.PlayCardAsync(table.GameId, player, card);
      else
        (_, lastPlay) = await TrackScenarioAsync(s =>
        {
          s.Post.Json(new CardRequest(card)).ToUrl($"/api/games/{table.GameId}/players/{player}/cards");
          s.StatusCodeShouldBeOk();
        });
    }

    var events = await EventsOf(table.GameId);
    events.OfType<V1.CardPlayed>().Should().HaveCount(24);
    events.OfType<V1.TrickWon>().Should().HaveCount(6);
    var scored = events.OfType<V1.HandScored>().Should().ContainSingle().Subject;
    scored.Should().Be(new V1.HandScored(Team.NorthSouth, ExpectedPoints, new GameScore(ExpectedPoints, 0)));
    events.Last().Should().Be(scored);
    lastPlay!.Executed.SingleMessage<GameChanged>().Should().Be(new GameChanged(table.GameId));

    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{table.GameId}"))!;
    view.Stage.Should().Be(GameStage.ReadyToDeal);
    view.Dealer.Should().Be(2);
    view.Scores.Should().Be(new ScoresView(ExpectedPoints, 0));
    view.Players.Should().OnlyContain(p => p.Cards == 0);
    view.LastTrick!.Plays.Should().HaveCount(4);                         // the hand's summary stays up until the next deal
    view.LastHand.Should().BeEquivalentTo(new HandResultView(1, new BidView(table.Cid.PlayerId, 2, Bid.One), Team.NorthSouth,
      Suit.Hearts, LoneSeat: null, ExpectedPoints, new TricksView(events.OfType<V1.TrickWon>().Count(t => t.Seat.Team == Team.NorthSouth),
        events.OfType<V1.TrickWon>().Count(t => t.Seat.Team == Team.EastWest))));

    await Host.DealAsync(table.GameId, table.Cid.PlayerId);              // the new dealer deals hand 2
    var second = (await SnapshotOf(table.GameId))!;
    second.HandNumber.Should().Be(2);
    second.Stage.Should().Be(GameStage.Bidding);
    second.CurrentSeat.Should().Be(new Seat(3));
    second.LastTrick.Should().BeNull();
    second.LastHand.Should().BeNull();
  }

  // What NorthSouth (bid One) makes from the seeded deal with Hearts trump: pinned from a run, it only
  // changes if the seed, the shuffle or a rule changes.
  private const int ExpectedPoints = 2;
}
