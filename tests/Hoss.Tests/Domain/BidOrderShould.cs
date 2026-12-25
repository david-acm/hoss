using Hoss.Domain;

namespace Hoss.Tests.Domain;

/// <summary>Who bids next. Seat 1 deals, so the round goes 2, 3, 0, 1; seats 0 and 2 are one team, 1 and 3 the other.</summary>
public class BidOrderShould
{
  private static readonly Seat Dealer = new(1);

  private static int? Next(params (int Seat, Bid Bid)[] bids) =>
    BidOrder.Next(Dealer, [.. bids.Select(b => new PlacedBid(new PlayerId(b.Seat + 1), new Seat(b.Seat), b.Bid))])?.Number;

  [Fact]
  public void Go_once_round_the_table_and_end_with_the_dealer()
  {
    Next().Should().Be(2);
    Next((2, Bid.Pass)).Should().Be(3);
    Next((2, Bid.Pass), (3, Bid.Two)).Should().Be(0);
    Next((2, Bid.Pass), (3, Bid.Two), (0, Bid.Pass)).Should().Be(1);
    Next((2, Bid.Pass), (3, Bid.Two), (0, Bid.Pass), (1, Bid.Pass)).Should().BeNull();
  }

  /// <summary>Whoever called it, dealer included: the caller's left, then the caller's right, then nobody.</summary>
  [Theory]
  [InlineData(2, 3, 1)]
  [InlineData(3, 0, 2)]
  [InlineData(0, 1, 3)]
  [InlineData(1, 2, 0)]
  public void Ask_both_opponents_of_a_Hoss_clockwise_from_the_caller(int caller, int first, int second)
  {
    var before = new[] { 2, 3, 0, 1 }.TakeWhile(s => s != caller).Select(s => (s, Bid.Pass)).ToArray();

    Next([.. before, (caller, Bid.Hoss)]).Should().Be(first);
    Next([.. before, (caller, Bid.Hoss), (first, Bid.Pass)]).Should().Be(second);
    Next([.. before, (caller, Bid.Hoss), (first, Bid.Pass), (second, Bid.Pass)]).Should().BeNull();
  }

  [Fact]
  public void End_at_a_Double_Hoss()
  {
    Next((2, Bid.Hoss), (3, Bid.DoubleHoss)).Should().BeNull();
    Next((2, Bid.Hoss), (3, Bid.Pass), (1, Bid.DoubleHoss)).Should().BeNull();
  }

  /// <summary>A hand stored under the earlier rule asked the dealer (seat 1) first: the other opponent is still asked.</summary>
  [Fact]
  public void Ask_the_other_opponent_when_the_dealer_already_answered() =>
    Next((2, Bid.Hoss), (1, Bid.Pass)).Should().Be(3);
}
