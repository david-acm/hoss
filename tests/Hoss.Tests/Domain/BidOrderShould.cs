using Hoss.Domain;

namespace Hoss.Tests.Domain;

/// <summary>Who may bid now. Seat 1 deals, so the round goes 2, 3, 0, 1; seats 0 and 2 are one team, 1 and 3 the other.</summary>
public class BidOrderShould
{
  private static readonly Seat Dealer = new(1);

  private static IReadOnlyList<PlacedBid> Bids(params (int Seat, Bid Bid)[] bids) =>
    [.. bids.Select(b => new PlacedBid(new PlayerId(b.Seat + 1), new Seat(b.Seat), b.Bid))];

  private static IEnumerable<int> Asked(params (int Seat, Bid Bid)[] bids) => BidOrder.Asked(Dealer, Bids(bids)).Select(s => s.Number);

  [Fact]
  public void Go_once_round_the_table_and_end_with_the_dealer()
  {
    Asked().Should().Equal(2);
    Asked((2, Bid.Pass)).Should().Equal(3);
    Asked((2, Bid.Pass), (3, Bid.Two)).Should().Equal(0);
    Asked((2, Bid.Pass), (3, Bid.Two), (0, Bid.Pass)).Should().Equal(1);
    Asked((2, Bid.Pass), (3, Bid.Two), (0, Bid.Pass), (1, Bid.Pass)).Should().BeEmpty();
  }

  /// <summary>Whoever called it, dealer included: the other three at once, then those who have not answered, then nobody.</summary>
  [Theory]
  [InlineData(2, 3, 0, 1)]
  [InlineData(3, 0, 1, 2)]
  [InlineData(0, 1, 2, 3)]
  [InlineData(1, 2, 3, 0)]
  public void Ask_everyone_but_the_caller_of_a_Hoss_at_the_same_time(int caller, int left, int partner, int right)
  {
    (int, Bid)[] called = [.. new[] { 2, 3, 0, 1 }.TakeWhile(s => s != caller).Select(s => (s, Bid.Pass)), (caller, Bid.Hoss)];

    Asked(called).Should().Equal(left, partner, right);
    Asked([.. called, (left, Bid.Pass)]).Should().Equal(partner, right);
    Asked([.. called, (partner, Bid.Pass)]).Should().Equal(left, right);
    Asked([.. called, (right, Bid.Pass), (left, Bid.Pass)]).Should().Equal(partner);
    Asked([.. called, (right, Bid.Pass), (partner, Bid.Pass), (left, Bid.Pass)]).Should().BeEmpty();
  }

  [Fact]
  public void Still_ask_the_others_after_a_Double_Hoss()
  {
    Asked((2, Bid.Hoss), (3, Bid.DoubleHoss)).Should().Equal(0, 1);
    Asked((2, Bid.Hoss), (3, Bid.DoubleHoss), (0, Bid.DoubleHoss)).Should().Equal(1);
    Asked((2, Bid.Hoss), (3, Bid.DoubleHoss), (0, Bid.DoubleHoss), (1, Bid.DoubleHoss)).Should().BeEmpty();
  }

  [Fact]
  public void Give_the_bidding_to_the_highest_bid_and_to_the_last_of_several_Double_Hosses()
  {
    BidOrder.Winner(Bids((2, Bid.Two), (3, Bid.Four), (0, Bid.Pass), (1, Bid.Pass))).Seat.Number.Should().Be(3);
    BidOrder.Winner(Bids((2, Bid.Hoss), (3, Bid.Pass), (1, Bid.Pass))).Seat.Number.Should().Be(2);
    BidOrder.Winner(Bids((2, Bid.Hoss), (3, Bid.DoubleHoss), (1, Bid.Pass))).Seat.Number.Should().Be(3);
    BidOrder.Winner(Bids((2, Bid.Hoss), (3, Bid.DoubleHoss), (1, Bid.DoubleHoss))).Seat.Number.Should().Be(1);
    BidOrder.Winner(Bids((2, Bid.Hoss), (1, Bid.DoubleHoss), (3, Bid.DoubleHoss), (0, Bid.DoubleHoss))).Seat.Number.Should().Be(0);
    BidOrder.Winner(Bids((2, Bid.Hoss), (0, Bid.DoubleHoss), (3, Bid.DoubleHoss), (1, Bid.Pass))).Seat.Number.Should().Be(3);
  }
}
