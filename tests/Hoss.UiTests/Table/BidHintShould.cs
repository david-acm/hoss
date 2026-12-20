using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;

namespace Hoss.UiTests.Table;

/// <summary>
/// Guided mode's bid hint: the server's estimate for your bid (about how many tricks your side takes with its best
/// trump, docs/decisions/0010-server-sends-results.md), worded as an estimate, never as a bid to make.
/// </summary>
public class BidHintShould
{
  [Fact]
  public void SayAboutHowManyTricksWithWhichTrump()
  {
    BidHint.For(new Advice(AdviceReason.WhatYouCanMake) { Bid = Bid.Three, Trump = Suit.Hearts, Tricks = 3 })
      .Should().Be($"≈ 3 tricks if {CardText.Symbol(Suit.Hearts)} is trump");
  }

  [Fact]
  public void SayOneTrickInTheSingular()
  {
    BidHint.For(new Advice(AdviceReason.TooWeak) { Bid = Bid.Pass, Trump = Suit.Clubs, Tricks = 1 })
      .Should().Be($"≈ 1 trick if {CardText.Symbol(Suit.Clubs)} is trump");
  }

  [Fact]
  public void SayTheEstimateWhateverTheAdvisedBid()
  {
    BidHint.For(new Advice(AdviceReason.GoHoss) { Bid = Bid.Hoss, Trump = Suit.Spades, Tricks = 6 })
      .Should().Be($"≈ 6 tricks if {CardText.Symbol(Suit.Spades)} is trump");
  }

  [Fact]
  public void SayNothingWithoutABidsEstimate()
  {
    BidHint.For(null).Should().BeNull();
    BidHint.For(new Advice(AdviceReason.StrongestSuit) { Trump = Suit.Spades }).Should().BeNull();
  }
}
