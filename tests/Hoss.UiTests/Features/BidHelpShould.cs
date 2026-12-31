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

  private IRenderedComponent<Game> OnYourBid(bool flag = true, bool first = true, int hand = 1, bool guided = true)
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.TapAndSee] = flag });
    Settings.SetGuided(guided);
    Api.Game = Dealt(GameStage.Bidding, dealer: 3, current: 0, "JH", "KS", "AH", "9C", "10D", "QH") with
    {
      HandNumber = hand,
      LegalBids = [Bid.Pass, Bid.One, Bid.Two, Bid.Three, Bid.Four, Bid.Five, Bid.Six, Bid.Hoss],
      Advice = new Advice(AdviceReason.WhatYouCanMake) { Bid = Bid.Three, Trump = Suit.Hearts, Tricks = 3 },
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
