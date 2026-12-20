using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Features.GetGame;
using static Hoss.Tests.Table;

namespace Hoss.Tests.Features.GetGame;

/// <summary>
/// Hard's advice is worked out once per game, version and seat, and a read waits for it only so long
/// (<see cref="AdviceCache.Budget"/>) before it takes Medium's.
/// </summary>
public class AdviceCacheShould
{
  private static readonly Seat SeatOfCid = new(2);
  private static readonly HossGame CidToBid = After();

  /// <summary>
  /// A cache whose budget no busy machine reaches, for the tests about what is cached and how it is seeded, not the time
  /// box (a cold first call on a loaded machine can pass the 250 ms default, and then Medium answers).
  /// </summary>
  private static AdviceCache Patient() => new(TimeProvider.System) { Budget = TimeSpan.FromMinutes(1) };

  [Fact]
  public async Task Work_out_the_advice_once_for_every_read_of_one_version()
  {
    var cache = Patient();

    var first = await cache.ForAsync(CidToBid, SeatOfCid, CancellationToken.None);
    var again = await cache.ForAsync(CidToBid, SeatOfCid, CancellationToken.None);

    again.Should().BeSameAs(first);
    cache.Computed.Should().Be(1);
  }

  [Fact]
  public async Task Advise_what_hard_advises_seeded_by_the_game_version_and_seat()
  {
    var cache = Patient();

    var advice = await cache.ForAsync(CidToBid, SeatOfCid, CancellationToken.None);

    advice.Should().Be(Advisor.For(BotView.For(CidToBid, SeatOfCid)!, BotLevel.Hard, new Random(AdviceCache.Seed(CidToBid, SeatOfCid))));
  }

  [Fact]
  public async Task Work_it_out_again_once_the_game_moved_on()
  {
    var cache = Patient();
    var later = HossGame.Fold(CidToBid, [Placed(Cid, Bid.Pass), Placed(Dee, Bid.Pass), Placed(Ann, Bid.Pass), Placed(Bob, Bid.Two),
      new HossEvents.V1.BiddingWon(Bob, Bid.Two)]);

    await cache.ForAsync(CidToBid, SeatOfCid, CancellationToken.None);
    var naming = await cache.ForAsync(later, new Seat(1), CancellationToken.None);

    naming!.Reason.Should().Be(AdviceReason.StrongestSuit);
    cache.Computed.Should().Be(2);
  }

  [Fact]
  public async Task Give_no_advice_to_a_seat_whose_move_it_is_not()
  {
    var cache = new AdviceCache(TimeProvider.System);

    (await cache.ForAsync(CidToBid, new Seat(0), CancellationToken.None)).Should().BeNull();
    cache.Computed.Should().Be(0);
  }

  [Fact]
  public async Task Take_mediums_advice_when_hard_runs_past_the_budget_and_keep_hards_for_the_next_read()
  {
    using var thinking = new ManualResetEventSlim();
    var hards = new Advice(AdviceReason.GoHoss) { Bid = Bid.Hoss };
    var cache = new AdviceCache(TimeProvider.System)
    {
      Budget = TimeSpan.Zero,
      Hard = (_, _) =>
      {
        thinking.Wait();
        return hards;
      },
    };

    var first = await cache.ForAsync(CidToBid, SeatOfCid, CancellationToken.None);
    thinking.Set();
    var next = await WhenWorkedOut(cache);

    first.Should().Be(Advisor.For(BotView.For(CidToBid, SeatOfCid)!, BotLevel.Medium, new Random(AdviceCache.Seed(CidToBid, SeatOfCid))));
    next.Should().BeSameAs(hards);
    cache.Computed.Should().Be(1);
  }

  // A zero budget still returns a finished task's result at once: poll until Hard's lands, for 10 s at most.
  private static async Task<Advice?> WhenWorkedOut(AdviceCache cache)
  {
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    while (true)
    {
      var advice = await cache.ForAsync(CidToBid, SeatOfCid, CancellationToken.None);
      if (advice?.Reason == AdviceReason.GoHoss)
        return advice;
      await Task.Delay(TimeSpan.FromMilliseconds(5), deadline.Token);
    }
  }
}
