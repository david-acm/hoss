using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.PlayCard;
using Hoss.Telemetry;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Slices;

public class PlayCardShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Play_the_first_card_and_pass_the_turn_clockwise()
  {
    var table = await Host.BiddingWonByCidAsync();
    await Host.SelectTrumpAsync(table.GameId, table.Cid.PlayerId, Suit.Hearts);
    var card = (await SnapshotOf(table.GameId))!.Hands[new Seat(2)][0];

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new { card = card.ToString() }).ToUrl($"/api/games/{table.GameId}/players/{table.Cid.PlayerId}/cards");
      s.StatusCodeShouldBeOk();
    });

    (await result.ReadAsJsonAsync<PlayCardResponse>()).Should().Be(new PlayCardResponse(
      table.GameId, table.Cid.PlayerId, card, GameStage.Playing, CurrentSeat: 3,
      TrickWonBy: null, HandPoints: null, NorthSouth: 0, EastWest: 0, Winner: null));
    (await EventsOf(table.GameId)).Last().Should().Be(new V1.CardPlayed(new PlayerId(table.Cid.PlayerId), card));

    var snapshot = (await SnapshotOf(table.GameId))!;
    snapshot.Hands[new Seat(2)].Should().HaveCount(5).And.NotContain(card);
    snapshot.TrickPlays.Should().Equal(new Play(new Seat(2), card));
    tracked.SingleGameChanged().Should().Be(new GameChanged(table.GameId));
  }

  [Fact]
  public async Task Answer_400_problem_details_and_append_nothing_for_a_card_out_of_turn()
  {
    var table = await Host.BiddingWonByCidAsync();
    await Host.SelectTrumpAsync(table.GameId, table.Cid.PlayerId, Suit.Hearts);
    var card = (await SnapshotOf(table.GameId))!.Hands[new Seat(3)][0];
    var before = (await EventsOf(table.GameId)).Count;

    var (result, tracked) = await TrackScenarioAsync(s =>
    {
      s.Post.Json(new CardRequest(card)).ToUrl($"/api/games/{table.GameId}/players/{table.Dee.PlayerId}/cards");
      s.StatusCodeShouldBe(400);
      s.ContentTypeShouldBe("application/problem+json");
    });

    (await result.ReadAsJsonAsync<ProblemDetails>())!.Title.Should().Be(nameof(NotYourTurn));
    (await EventsOf(table.GameId)).Should().HaveCount(before);
    tracked.Executed.MessagesOf<GameChanged>().Should().BeEmpty();
  }

  [Fact]
  public async Task Time_every_saved_turn_and_not_a_rejected_one()
  {
    var turns = Host.Services.GetRequiredService<TurnMetrics>();   // this host's only: other hosts run at the same time
    var stages = new ConcurrentQueue<string>();
    using var listener = new MeterListener();
    listener.InstrumentPublished = (instrument, l) => { if (ReferenceEquals(instrument.Meter.Scope, turns)) l.EnableMeasurementEvents(instrument); };
    listener.SetMeasurementEventCallback<double>((_, _, tags, _) =>
    {
      foreach (var tag in tags)
        if (tag is { Key: "stage", Value: string stage })
          stages.Enqueue(stage);
    });
    listener.Start();

    var table = await Host.BiddingWonByCidAsync();
    await Host.SelectTrumpAsync(table.GameId, table.Cid.PlayerId, Suit.Hearts);
    string[] beforePlay = ["bidding", "bidding", "bidding", "bidding", "trump"];
    stages.Should().Equal(beforePlay);
    var hands = (await SnapshotOf(table.GameId))!.Hands;

    await Play(table.Dee.PlayerId, hands[new Seat(3)][0], 400);
    stages.Should().Equal(beforePlay, "it was not Dee's turn");

    await Play(table.Cid.PlayerId, hands[new Seat(2)][0], 200);
    stages.Should().Equal([.. beforePlay, "play"]);

    Task Play(int player, Card card, int status) => TrackScenarioAsync(s =>
    {
      s.Post.Json(new CardRequest(card)).ToUrl($"/api/games/{table.GameId}/players/{player}/cards");
      s.StatusCodeShouldBe(status);
    });
  }
}
