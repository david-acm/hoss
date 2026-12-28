using Hoss.Domain;
using Hoss.Features.AskPartnerCard;
using Hoss.Features.GetGame;
using Hoss.Features.GivePartnerCard;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>The Hoss swap screens: Ana (seat 0) plays alone with spades trump, her partner Cy (seat 2) sits out.</summary>
public sealed class ExchangeShould : UiTest
{
  private const int Ana = 1, Ben = 2, Cy = 3;

  private static readonly string[] AnasHand = ["JS", "JC", "KS", "QS", "AH", "9D"];
  private static readonly string[] CysHand = ["AS", "9S", "QH", "AD", "KD", "10C"];
  private static readonly PartnerAsk BestSpade = new(PartnerCardRequest.BestOf, Suit.Spades);

  private static string AskPath => $"/api/games/{Code}/players/{Ana}/partner-card";

  private static string GivePath => $"/api/games/{Code}/players/{Cy}/given-card";

  private IRenderedComponent<Game> Open(GameResponse game, int playerId)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  [Fact]
  public void AskForTheBestTrumpByDefault()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.FindAll("[data-testid=stage-placeholder]").Should().BeEmpty();
    TextOf(cut.Find("[data-testid=exchange-ask] .exchange-title")).Should().Be("SWAP WITH CY?");
    TextOf(cut.Find("[data-testid=swap-ask]")).Should().Be("ASK CY FOR THE BEST");
    cut.Find("[data-testid=swap-ask] .suit-chip").GetAttribute("aria-label").Should().Be("spades", "spades are trump");
    cut.Find("[data-testid=status]").TextContent.Should().Be("PICK A CARD TO GIVE UP");
  }

  [Fact]
  public void KeepTheOtherAsksBehindAQuietLinkAndOfferTheSkip()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.FindAll("[data-testid=exchange-ask] button").Select(b => b.GetAttribute("data-testid")).Should()
      .Equal("ask-other", "ask-skip");
    TextOf(cut.Find("[data-testid=ask-other]")).Should().Be("Ask for something else");
    TextOf(cut.Find("[data-testid=ask-skip]")).Should().Be("NO THANKS · PLAY MY 6");
  }

  [Fact]
  public void OfferEveryAskBehindTheLinkWithTrumpChosen()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.Find("[data-testid=ask-other]").Click();

    cut.FindAll("[data-testid=exchange-ask] button").Select(b => b.GetAttribute("data-testid")).Should()
      .Equal("ask-Spades", "ask-Hearts", "ask-Diamonds", "ask-Clubs", "ask-best-card", "ask-skip");
    TextOf(cut.Find("[data-testid=ask-best-card]")).Should().Be("BEST CARD · CY CHOOSES");
    cut.Find("[data-testid=ask-Spades]").GetAttribute("aria-pressed").Should().Be("true");
    cut.Find("[data-testid=ask-Hearts]").GetAttribute("aria-pressed").Should().Be("false");
    cut.FindAll("[data-testid=swap-ask]").Should().BeEmpty();
  }

  [Fact]
  public void WaitOnlyForTheCardToGiveUp()
  {
    var cut = Open(HossSwap(AnasHand), Ana);
    cut.Find("[data-testid=swap]").HasAttribute("disabled").Should().BeTrue("no card to give up yet");
    cut.Find("[data-testid=swap]").TextContent.Trim().Should().Be("ASK FOR BEST ♠︎ & GIVE UP A CARD");

    cut.Find("[data-testid=card-9D]").Click();

    cut.Find("[data-testid=swap]").HasAttribute("disabled").Should().BeFalse();
  }

  /// <summary>The pixel display face has no suit glyphs: they fell back to a ~5px glyph, so they are drawn in the body face.</summary>
  [Fact]
  public void DrawTheSuitsOnTheSwapButtonInTheBodyFace()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.Find("[data-testid=card-9D]").Click();

    cut.FindAll("[data-testid=swap] .suit-glyph").Select(g => g.TextContent).Should().Equal("♠︎", "♦︎");
  }

  [Fact]
  public void SwapInOneMoveAskingTheBestTrumpAndGivingUpACard()
  {
    var cut = Open(HossSwap(AnasHand), Ana);
    Api.Reply(HttpMethod.Post, AskPath, new AskPartnerCardResponse(Code, Ana, PartnerCardRequest.BestOf, Suit.Spades, GameStage.Exchanging, 2));

    cut.Find("[data-testid=card-9D]").Click();

    cut.Find("[data-testid=card-9D] [data-testid=card-tag]").TextContent.Should().Be("GIVE UP");
    cut.Find("[data-testid=swap]").TextContent.Trim().Should().Be("ASK FOR BEST ♠︎ & GIVE UP 9♦︎");
    cut.Find("[data-testid=swap]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<PartnerCardBody>(HttpMethod.Post, AskPath).Should()
      .Be(new PartnerCardBody(PartnerCardRequest.BestOf, Suit.Spades, Card.Parse("9D"))));
  }

  [Fact]
  public void AskForTheBestOfAnotherSuit()
  {
    var cut = Open(HossSwap(AnasHand), Ana);
    Api.Reply(HttpMethod.Post, AskPath, new AskPartnerCardResponse(Code, Ana, PartnerCardRequest.BestOf, Suit.Hearts, GameStage.Exchanging, 2));

    cut.Find("[data-testid=ask-other]").Click();
    cut.Find("[data-testid=ask-Hearts]").Click();
    cut.Find("[data-testid=card-9D]").Click();

    cut.Find("[data-testid=swap-ask] .suit-chip").GetAttribute("aria-label").Should().Be("hearts");
    cut.FindAll("[data-testid=ask-Hearts]").Should().BeEmpty("choosing closes the other asks");
    cut.Find("[data-testid=swap]").TextContent.Trim().Should().Be("ASK FOR BEST ♥︎ & GIVE UP 9♦︎");
    cut.Find("[data-testid=swap]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<PartnerCardBody>(HttpMethod.Post, AskPath).Should()
      .Be(new PartnerCardBody(PartnerCardRequest.BestOf, Suit.Hearts, Card.Parse("9D"))));
  }

  [Fact]
  public void AskForTheBestCard()
  {
    var cut = Open(HossSwap(AnasHand), Ana);
    Api.Reply(HttpMethod.Post, AskPath, new AskPartnerCardResponse(Code, Ana, PartnerCardRequest.BestCard, null, GameStage.Exchanging, 2));

    cut.Find("[data-testid=card-AH]").Click();
    cut.Find("[data-testid=ask-other]").Click();
    cut.Find("[data-testid=ask-best-card]").Click();

    TextOf(cut.Find("[data-testid=swap-ask]")).Should().Be("ASK CY FOR THE BEST CARD");
    cut.Find("[data-testid=swap]").TextContent.Trim().Should().Be("ASK FOR BEST CARD & GIVE UP A♥︎");
    cut.Find("[data-testid=swap]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<PartnerCardBody>(HttpMethod.Post, AskPath).Should()
      .Be(new PartnerCardBody(PartnerCardRequest.BestCard, null, Card.Parse("AH"))));
  }

  [Fact]
  public void GoBackToTheBestTrumpByChoosingItAgain()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.Find("[data-testid=ask-other]").Click();
    cut.Find("[data-testid=ask-best-card]").Click();
    cut.Find("[data-testid=ask-other]").Click();
    cut.Find("[data-testid=ask-Spades]").Click();
    cut.Find("[data-testid=card-9D]").Click();

    cut.Find("[data-testid=swap]").TextContent.Trim().Should().Be("ASK FOR BEST ♠︎ & GIVE UP 9♦︎");
  }

  [Fact]
  public void SkipTheSwapAndKeepTheDealtSix()
  {
    var cut = Open(HossSwap(AnasHand), Ana);
    Api.Reply(HttpMethod.Post, AskPath, new AskPartnerCardResponse(Code, Ana, PartnerCardRequest.Skip, null, GameStage.Playing, 1));

    cut.Find("[data-testid=card-9D]").Click();
    cut.Find("[data-testid=ask-skip]").Click();

    cut.FindAll("[data-testid=card-tag]").Should().BeEmpty("a skip gives nothing up");
    cut.Find("[data-testid=ask-skip]").GetAttribute("aria-pressed").Should().Be("true");
    cut.FindAll("[data-testid=swap-ask], [data-testid=ask-other]").Should().BeEmpty("nothing is asked");
    cut.Find("[data-testid=status]").TextContent.Should().Be("NO SWAP · PLAY YOUR 6");
    cut.Find("[data-testid=swap]").TextContent.Trim().Should().Be("NO SWAP · PLAY MY 6");
    cut.Find("[data-testid=swap]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<PartnerCardBody>(HttpMethod.Post, AskPath).Should()
      .Be(new PartnerCardBody(PartnerCardRequest.Skip)));
  }

  [Fact]
  public void TakeBackTheSkipOnASecondTapAndAskForTheBestTrumpAgain()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.Find("[data-testid=ask-skip]").Click();
    cut.Find("[data-testid=ask-skip]").Click();
    cut.Find("[data-testid=card-9D]").Click();

    cut.Find("[data-testid=ask-skip]").GetAttribute("aria-pressed").Should().Be("false");
    cut.Find("[data-testid=swap-ask] .suit-chip").GetAttribute("aria-label").Should().Be("spades");
    cut.Find("[data-testid=swap]").TextContent.Trim().Should().Be("ASK FOR BEST ♠︎ & GIVE UP 9♦︎");
  }

  [Fact]
  public void TakeBackTheCardToGiveUpOnASecondTap()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.Find("[data-testid=card-9D]").Click();
    cut.Find("[data-testid=card-9D]").Click();

    cut.FindAll("[data-testid=card-tag]").Should().BeEmpty();
    cut.Find("[data-testid=swap]").HasAttribute("disabled").Should().BeTrue();
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void ShowThePartnerTheAskWithTheMatchingBestCardSuggested()
  {
    var cut = Open(HossSwap(CysHand, BestSpade), Cy);

    TextOf(cut.Find("[data-testid=exchange-give]")).Should().Be("ANA ASKS FOR YOUR BEST");
    cut.Find("[data-testid=exchange-give] .suit-chip").GetAttribute("aria-label").Should().Be("spades");
    cut.Find("[data-testid=card-AS] [data-testid=card-tag]").TextContent.Should().Be("BEST ♠︎");
    cut.Find("[data-testid=card-AS]").GetAttribute("aria-pressed").Should().Be("true");
    cut.Find("[data-testid=give]").TextContent.Trim().Should().Be("GIVE A♠︎ TO ANA");
    cut.Find("[data-testid=status]").TextContent.Should().Be("GIVE A CARD TO ANA");
  }

  [Fact]
  public void LetThePartnerGiveAnyCard()
  {
    var cut = Open(HossSwap(CysHand, BestSpade), Cy);
    Api.Reply(HttpMethod.Post, GivePath, new GivePartnerCardResponse(Code, Cy, Card.Parse("10C"), GameStage.Playing, 1));

    cut.Find("[data-testid=card-10C]").Click();
    cut.Find("[data-testid=give]").TextContent.Trim().Should().Be("GIVE 10♣︎ TO ANA");
    cut.Find("[data-testid=card-AS] [data-testid=card-tag]").TextContent.Should().Be("BEST ♠︎", "the suggestion stays marked");
    cut.Find("[data-testid=give]").Click();

    cut.WaitForAssertion(() => Api.BodyOf<GiveCardBody>(HttpMethod.Post, GivePath).Should().Be(new GiveCardBody(Card.Parse("10C"))));
  }

  [Fact]
  public void ShowThePartnerTheBestCardAsk()
  {
    var cut = Open(HossSwap(CysHand, new PartnerAsk(PartnerCardRequest.BestCard, null)), Cy);

    TextOf(cut.Find("[data-testid=exchange-give]")).Should().Be("ANA ASKS FOR YOUR BEST CARD");
    cut.Find("[data-testid=card-AS] [data-testid=card-tag]").TextContent.Should().Be("BEST CARD");
  }

  [Fact]
  public void KeepThePartnerWaitingUntilTheAsk()
  {
    var cut = Open(HossSwap(CysHand), Cy);

    TextOf(cut.Find("[data-testid=exchange-waiting]")).Should().Be("ANA PLAYS ALONE Deciding on a swap with you");
    cut.FindAll("[data-testid=hand] button").Should().BeEmpty();
    cut.FindAll("[data-testid=give]").Should().BeEmpty();
  }

  [Fact]
  public void ShowTheDefendersWhoPlaysAlone()
  {
    var cut = Open(HossSwap(["KH", "9C"]), Ben);

    TextOf(cut.Find("[data-testid=exchange-waiting]")).Should().Be("ANA PLAYS ALONE Deciding on a swap with Cy");
    cut.FindAll("[data-testid=hand] button").Should().BeEmpty();
  }

  [Fact]
  public void ShowTheDefendersWhatWasAsked()
  {
    var cut = Open(HossSwap(["KH", "9C"], BestSpade), Ben);

    TextOf(cut.Find("[data-testid=exchange-waiting]")).Should().Be("ANA PLAYS ALONE Asked Cy for the best ♠︎");
    cut.FindAll("[data-testid=swap], [data-testid=give]").Should().BeEmpty();
  }

  [Fact]
  public void ShowTheLonePlayerWhatTheyAskedFor()
  {
    var cut = Open(HossSwap(AnasHand[..5], new PartnerAsk(PartnerCardRequest.BestCard, null)), Ana);

    TextOf(cut.Find("[data-testid=exchange-waiting]")).Should().Be("YOU PLAY ALONE Asked Cy for the best card");
  }

  [Fact]
  public void CallItADoubleHossForTheDealer()
  {
    var game = HossSwap(["KH"], bid: Bid.DoubleHoss) with { Dealer = 0 };

    var cut = Open(game, Ben);

    TextOf(cut.Find("[data-testid=exchange-waiting] .exchange-title")).Should().Be("ANA PLAYS DOUBLE HOSS");
  }

  [Fact]
  public void ShowTrumpOnTheTableDuringTheSwap()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.Find("[data-testid=trump-mark]").GetAttribute("data-suit").Should().Be("Spades");
    cut.FindAll("[data-testid=table-pills]").Should().BeEmpty();
  }

  [Fact]
  public void ShowARejectedSwapInTheStatusLine()
  {
    var cut = Open(HossSwap(AnasHand), Ana);
    Api.Reject(HttpMethod.Post, AskPath, nameof(PartnerCardAlreadyAsked));

    cut.Find("[data-testid=card-9D]").Click();
    cut.Find("[data-testid=swap]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=status]").TextContent.Should().Be("The swap was already asked for."));
  }

  [Fact]
  public void DimTheCardBacksOfThePartnerWhoSitsOut()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    cut.Find("[data-testid=card-backs-2]").ClassList.Should().Contain("out");
    cut.Find("[data-testid=card-backs-1]").ClassList.Should().NotContain("out");
  }

  [Fact]
  public void TellThePartnerOnTheirOwnBadgeThatTheySitOut()
  {
    var cut = Open(HossSwap(CysHand, new PartnerAsk(PartnerCardRequest.BestOf, Suit.Spades)), Cy);

    TextOf(cut.Find("[data-testid=my-badge]")).Should().Be("CY SITS OUT");
  }

  [Fact]
  public void NotTagTheLonePlayersOwnBadge()
  {
    var cut = Open(HossSwap(AnasHand), Ana);

    TextOf(cut.Find("[data-testid=my-badge]")).Should().Be("ANA");
  }

  [Fact]
  public void TagTheReceivedCardInTheLonePlayersHand()
  {
    var game = Playing(["JS", "KS", "AH", "AS"], current: 1, leader: 1, plays: [], trump: Suit.Spades)
      with { LoneSeat = 0, SittingOut = 2, ReceivedCard = Card.Parse("AS") };

    var cut = Open(game, Ana);

    cut.Find("[data-testid=hand] [data-testid=card-AS] [data-testid=card-tag]").TextContent.Should().Be("FROM CY");
  }
}
