using Hoss.Domain;

namespace Hoss.Tests.Domain;

public class BidRulesShould
{
  private static readonly PlayerId Ann = new(1);

  [Fact]
  public void Offer_every_number_and_Hoss_to_the_first_bidder() =>
    BidRules.Legal(isDealer: false, []).Should()
      .Equal(Bid.Pass, Bid.One, Bid.Two, Bid.Three, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss);

  [Fact]
  public void Offer_only_bids_above_the_highest_so_far() =>
    BidRules.Legal(isDealer: false, [Bid.Two, Bid.Pass, Bid.Three]).Should()
      .Equal(Bid.Pass, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss);

  [Fact]
  public void Not_let_a_stuck_dealer_pass() =>
    BidRules.Legal(isDealer: true, [Bid.Pass, Bid.Pass, Bid.Pass]).Should()
      .Equal(Bid.One, Bid.Two, Bid.Three, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss);

  [Fact]
  public void Offer_whoever_may_answer_a_Hoss_a_Double_Hoss_or_a_pass()
  {
    BidRules.Legal(isDealer: true, [Bid.Hoss]).Should().Equal(Bid.Pass, Bid.DoubleHoss);
    BidRules.Legal(isDealer: false, [Bid.Two, Bid.Hoss, Bid.Pass]).Should().Equal(Bid.Pass, Bid.DoubleHoss);
    BidRules.Legal(isDealer: false, [Bid.Hoss, Bid.DoubleHoss]).Should().Equal([Bid.Pass, Bid.DoubleHoss], "the last Double Hoss gets it");
  }

  [Fact]
  public void Never_offer_a_Double_Hoss_without_a_Hoss_to_answer()
  {
    BidRules.Legal(isDealer: false, [Bid.Two]).Should().NotContain(Bid.DoubleHoss);
    BidRules.Legal(isDealer: true, [Bid.Two, Bid.Pass, Bid.Pass]).Should().NotContain(Bid.DoubleHoss);
  }

  [Fact]
  public void Name_why_a_bid_is_refused()
  {
    BidRules.Reject(Ann, Bid.Two, isDealer: false, [Bid.Three]).Should().Be(new BidTooLow(Bid.Two, Bid.Three));
    BidRules.Reject(Ann, Bid.Pass, isDealer: true, [Bid.Pass]).Should().Be(new DealerMustBid(Ann));
    BidRules.Reject(Ann, Bid.DoubleHoss, isDealer: true, [Bid.Six]).Should().Be(new DoubleHossNotAllowed(Ann));
    BidRules.Reject(Ann, (Bid)7, isDealer: false, []).Should().Be(new UnknownBid((Bid)7));
    BidRules.Reject(Ann, Bid.Four, isDealer: false, [Bid.Three]).Should().BeNull();
  }
}
