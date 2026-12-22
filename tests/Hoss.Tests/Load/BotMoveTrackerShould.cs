using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Load;
using static Hoss.Domain.HossEvents;
using static Hoss.Tests.Lobby;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Load;

// Ann (seat 0) and three bots: Ada (id 2, seat 1) deals, so Bix (id 3, seat 2) bids first, then Cleo (id 4, seat 3), Ann, Ada.
public class BotMoveTrackerShould
{
  private static readonly PlayerId Ada = new(2);
  private static readonly PlayerId Bix = new(3);
  private static readonly PlayerId Cleo = new(4);

  private static GameResponse View(long version, params object[] after) =>
    GameView.For(Given([.. BotTable.AnnAndThreeBots, Dealt, .. after]), Ann) with { Version = version };

  private static TimeSpan Seconds(double s) => TimeSpan.FromSeconds(s);

  [Fact]
  public void Time_a_bot_bid_from_the_push_that_made_it_due_to_the_push_that_showed_it()
  {
    var tracker = new BotMoveTracker();

    tracker.Observe(View(10), Seconds(1)).Should().BeNull();                            // Bix's first bid: not timed
    tracker.Observe(View(11, Placed(Bix, Bid.Pass)), Seconds(4)).Should().BeNull();       // Cleo is due
    tracker.Observe(View(12, Placed(Bix, Bid.Pass), Placed(Cleo, Bid.Pass)), Seconds(5.4)).Should().Be(Seconds(1.4));
  }

  [Fact]
  public void Time_the_last_bid_that_ends_the_bidding()
  {
    var tracker = new BotMoveTracker();
    object[] three = [Placed(Bix, Bid.Pass), Placed(Cleo, Bid.Pass), Placed(Ann, Bid.One)];

    tracker.Observe(View(13, three), Seconds(10)).Should().BeNull();                     // Ada (bot) is due
    tracker.Observe(View(15, [.. three, Placed(Ada, Bid.Pass), new V1.BiddingWon(Ann, Bid.One)]), Seconds(11.3))
      .Should().Be(Seconds(1.3));
  }

  [Fact]
  public void Not_time_a_view_that_skipped_a_move_or_a_view_seen_twice()
  {
    var tracker = new BotMoveTracker();
    object[] one = [Placed(Bix, Bid.Pass)];

    tracker.Observe(View(11, one), Seconds(4)).Should().BeNull();
    tracker.Observe(View(11, one), Seconds(4.5)).Should().BeNull();                       // the same view again
    tracker.Observe(View(13, [.. one, Placed(Cleo, Bid.Pass), Placed(Ann, Bid.One)]), Seconds(8)).Should().BeNull();   // two moves
  }

  [Fact]
  public void Not_time_a_person_s_move()
  {
    var tracker = new BotMoveTracker();
    object[] two = [Placed(Bix, Bid.Pass), Placed(Cleo, Bid.Pass)];

    tracker.Observe(View(12, two), Seconds(5)).Should().BeNull();                        // Ann is due: a person
    tracker.Observe(View(13, [.. two, Placed(Ann, Bid.One)]), Seconds(9)).Should().BeNull();
  }

  [Fact]
  public void Count_cards_across_a_trick_won()
  {
    var hand = SpadesHand[0];
    var before = new GameResponse(1, [], true, []) { Stage = GameStage.Playing, CurrentTrick = new TrickView(2, [new(2, hand.Plays[0].Card), new(3, hand.Plays[1].Card), new(0, hand.Plays[2].Card)], null) };
    var after = before with { CurrentTrick = new TrickView(2, [], null), TricksTaken = new TricksView(1, 0) };

    BotMoveTracker.Progress(after).Should().Be(BotMoveTracker.Progress(before) + 1);
    BotMoveTracker.Progress(after with { LoneSeat = 0, TricksTaken = new TricksView(2, 0) }).Should().Be(6);
  }
}
