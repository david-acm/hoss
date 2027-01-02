using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Features;

/// <summary>
/// The real game that the first game leads to (<c>?first=true</c>, the TapAndSee flag): on your bid in its first three hands the
/// hint says what your cards come to and the suggested bid is lit, with every other bid open. HOSS looks like the other bids.
/// </summary>
public sealed class BidHelpShould : UiTest
{
  private const int Ana = 1;

  private IRenderedComponent<Game> OnYourBid(bool flag = true, bool first = true, int hand = 1, bool guided = true, Advice? advice = null, params BidView[] bids)
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TapAndSee] = flag });
    Settings.SetGuided(guided);
    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS", "AH", "9C", "10D", "QH") with
    {
      HandNumber = hand,
      LegalBids = [Bid.Pass, Bid.One, Bid.Two, Bid.Three, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss],
      Bids = bids,
      Advice = advice ?? new Advice(AdviceReason.WhatYouCanMake) { Bid = Bid.Three, Trump = Suit.Hearts, Tricks = 3 },
    };
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}{(first ? "&first=true" : "")}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForElement("[data-testid=bid-pad]");
    return cut;
  }

  [Theory]
  [InlineData(1)]
  [InlineData(3)]
  public void SayWhatTheCardsComeToAndLightThatBid(int hand)
  {
    var cut = OnYourBid(hand: hand);

    TextOf(cut.Find("[data-testid=bid-hint]")).Should().StartWith("≈ 3 tricks if ♥");
    cut.FindAll("[data-testid=bid-pad] [data-coach=focus]").Select(b => b.GetAttribute("data-testid")).Should().Equal("bid-Three");
    cut.FindAll("[data-testid=bid-pad] button:not([disabled])").Should().HaveCount(8, "every bid is still theirs to make");
  }

  [Fact]
  public void SayWhyPassIsLitWhenThePartnerHasTheBid()
  {
    // Seen on the dev site: "≈ 4 tricks if ♣ is trump" beside a lit PASS.
    var cut = OnYourBid(advice: new Advice(AdviceReason.PartnerHasTheBid) { Bid = Bid.Pass, Trump = Suit.Clubs, Tricks = 4 },
      bids: [new BidView(3, 2, Bid.Two)]);

    TextOf(cut.Find("[data-testid=bid-hint]")).Should().Be("Cy has the bid, so pass");
    cut.FindAll("[data-testid=bid-pad] [data-coach=focus]").Select(b => b.GetAttribute("data-testid")).Should().Equal("bid-Pass");
  }

  [Fact]
  public void SayWhyPassIsLitWhenTheOthersWentHoss()
  {
    var cut = OnYourBid(advice: new Advice(AdviceReason.TheyWentHoss) { Bid = Bid.Pass, Trump = Suit.Clubs, Tricks = 3 },
      bids: [new BidView(2, 1, Bid.Hoss)]);

    TextOf(cut.Find("[data-testid=bid-hint]")).Should().Be("Ben went Hoss, so pass");
  }

  [Theory]
  [InlineData(4, "3 is enough to win the bid")]
  [InlineData(3, "≈ 3 tricks if ♣")]
  public void SayWhyALowerBidThanTheEstimateIsLit(int tricks, string says)
  {
    var cut = OnYourBid(advice: new Advice(AdviceReason.LeastThatWins) { Bid = Bid.Three, Trump = Suit.Clubs, Tricks = tricks });

    TextOf(cut.Find("[data-testid=bid-hint]")).Should().StartWith(says);
  }

  [Theory]
  [InlineData(false, true, 1, true)]
  [InlineData(true, false, 1, true)]
  [InlineData(true, true, 4, true)]
  [InlineData(true, true, 1, false)]
  public void SayNothingWithoutTheFlagElsewhereLaterOnOrWithGuidedOff(bool flag, bool first, int hand, bool guided)
  {
    var cut = OnYourBid(flag, first, hand, guided);

    cut.FindAll("[data-testid=bid-hint], [data-testid=bid-pad] [data-coach=focus]").Should().BeEmpty();
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void MakeHossAnOrdinaryBidWithTheFlagOn(bool flag)
  {
    var cut = OnYourBid(flag, first: false);

    cut.Find("[data-testid=bid-Hoss]").ClassList.Contains("hoss").Should().Be(!flag);
  }
}
