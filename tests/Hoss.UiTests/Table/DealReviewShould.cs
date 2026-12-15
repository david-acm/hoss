using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

public sealed class DealReviewShould
{
  private static readonly string Hearts = CardText.Symbol(Suit.Hearts), Diamonds = CardText.Symbol(Suit.Diamonds);

  [Fact]
  public void ListTheViewerThenTheirPartnerThenTheOpponents()
  {
    var review = DealReview.For(TableView.For(SeeTheHands(), playerId: 2))!;   // Ben, seat 1

    review.HandNumber.Should().Be(9);
    review.Rows.Select(r => (r.Seat, r.Name, r.Us)).Should().Equal((1, "You", true), (3, "Dee", true), (2, "Cy", false), (0, "Ana", false));
  }

  [Fact]
  public void ShowEachSeatsCardsInTheHandsTrumpOrder()
  {
    var review = DealReview.For(TableView.For(SeeTheHands(), playerId: 1))!;

    // Hearts trump: the JH (right bar) and the JD (left bar) lead the trump group.
    review.Rows[0].Cards.Should().Equal(Cards("JH", "JD", "AH", "QC", "10D", "9S"));
  }

  [Fact]
  public void TagTheDealerAndTheWinningBid()
  {
    var review = DealReview.For(TableView.For(SeeTheHands(), playerId: 1))!;

    review.Rows.Single(r => r.Seat == 0).Tags.Should().Equal("BID 4");
    review.Rows.Single(r => r.Seat == 2).Tags.Should().Equal("DEALER");
    review.Rows.Single(r => r.Seat == 3).Tags.Should().BeEmpty();
    review.SwapLine.Should().BeNull();
  }

  [Fact]
  public void SayWhatTheLonePlayerAskedForAndGot()
  {
    var game = SeeTheHands(lone: 0) with
    {
      LastDeal = SeeTheHands().LastDeal! with
      {
        Swap = new SwapView(LoneSeat: 0, Partner: 2, new PartnerAsk(PartnerCardRequest.BestOf, Suit.Diamonds), Card.Parse("KD")),
      },
    };

    var review = DealReview.For(TableView.For(game, playerId: 2))!;

    review.SwapLine.Should().Be($"Ana asked Cy for the best {Diamonds} · got K{Diamonds}");
    review.Rows.Single(r => r.Seat == 2).Tags.Should().Equal("DEALER", "SAT OUT");
    review.Rows.Single(r => r.Seat == 0).Tags.Should().Equal("HOSS");
  }

  [Fact]
  public void SayALonePlayerSkippedTheSwap()
  {
    var game = SeeTheHands(lone: 0) with
    {
      LastDeal = SeeTheHands().LastDeal! with { Swap = new SwapView(0, 2, new PartnerAsk(PartnerCardRequest.Skip, null), Given: null) },
    };

    DealReview.For(TableView.For(game, playerId: 1))!.SwapLine.Should().Be("You played alone, no swap");
  }

  [Fact]
  public void HaveNothingToShowWithoutAScoredDeal()
  {
    DealReview.For(TableView.For(Scored(), playerId: 1)).Should().BeNull();
    _ = Hearts;
  }
}
