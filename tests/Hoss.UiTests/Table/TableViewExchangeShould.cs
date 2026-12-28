using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

// Ana (seat 0) went Hoss with spades trump; Cy (seat 2) sits out; Ben (seat 1) defends.
public sealed class TableViewExchangeShould
{
  private const int Ana = 1, Ben = 2, Cy = 3;

  private static readonly PartnerAsk BestSpade = new(PartnerCardRequest.BestOf, Suit.Spades);

  [Fact]
  public void LetOnlyTheLonePlayerAskBeforeTheAsk()
  {
    var game = HossSwap(["JS", "9D"]);

    TableView.For(game, Ana).IsAskingPartner.Should().BeTrue();
    TableView.For(game, Cy).IsAskingPartner.Should().BeFalse();
    TableView.For(game, Cy).IsGivingCard.Should().BeFalse("nothing was asked yet");
  }

  [Fact]
  public void LetOnlyThePartnerGiveOnceAsked()
  {
    var game = HossSwap(["AS", "9S"], BestSpade);

    TableView.For(game, Cy).IsGivingCard.Should().BeTrue();
    TableView.For(game, Ana).IsAskingPartner.Should().BeFalse();
    TableView.For(game, Ben).IsGivingCard.Should().BeFalse();
  }

  [Fact]
  public void SuggestTheBestCardOfTheSuitAskedCountingTheLeftBar()
  {
    var view = TableView.For(HossSwap(["AS", "9S", "JC", "AH"], BestSpade), Cy);

    view.SuggestedGift.Should().Be(Card.Parse("JC"), "with spades trump the J♣ is the left bar, a spade");
    view.AskTag.Should().Be("BEST ♠︎");
  }

  [Fact]
  public void SuggestTheStrongestCardForYourBestCard()
  {
    var view = TableView.For(HossSwap(["AH", "10S", "KD"], new PartnerAsk(PartnerCardRequest.BestCard, null)), Cy);

    view.SuggestedGift.Should().Be(Card.Parse("10S"), "any trump beats any other card");
    view.AskTag.Should().Be("BEST CARD");
  }

  [Fact]
  public void AskForTheBestTrumpByDefault() =>
    TableView.For(HossSwap(["JS", "9D"]), Ana).DefaultAsk.Should().Be(BestSpade);

  [Fact]
  public void SuggestNothingWhenThePartnerHasNoneOfTheSuitAsked() =>
    TableView.For(HossSwap(["AH", "KD"], BestSpade), Cy).SuggestedGift.Should().BeNull();

  [Theory]
  [InlineData(Ana, false, "PICK A CARD TO GIVE UP")]
  [InlineData(Cy, false, "Waiting for Ana to swap")]
  [InlineData(Ben, false, "Waiting for Ana to swap")]
  [InlineData(Cy, true, "GIVE A CARD TO ANA")]
  [InlineData(Ana, true, "Waiting for Cy to swap")]
  [InlineData(Ben, true, "Waiting for Cy to swap")]
  public void SayWhoseMoveTheSwapIs(int viewer, bool asked, string status) =>
    TableView.For(HossSwap(["AH"], asked ? BestSpade : null), viewer).Status.Line.Should().Be(status);

  [Fact]
  public void TagTheCardThePartnerGaveInTheLonePlayersHand()
  {
    var game = Playing(["KS", "AH"], current: 1, leader: 1, plays: []) with { LoneSeat = 0, SittingOut = 2, ReceivedCard = Card.Parse("AH") };

    var view = TableView.For(game, Ana);

    view.TagOf(Card.Parse("AH")).Should().Be("FROM CY");
    view.TagOf(Card.Parse("KS")).Should().BeNull();
  }
}
