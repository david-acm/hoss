using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The Hoss swap while a player is making it: Ana (seat 0) plays alone with spades trump, her partner Cy (seat 2) sits
/// out. The swap's screens are ExchangeShould's.
/// </summary>
public sealed class SwapChoiceShould
{
  private const int Ana = 1, Ben = 2, Cy = 3;

  private static readonly PartnerAsk BestSpade = new(PartnerCardRequest.BestOf, Suit.Spades);
  private static readonly PartnerAsk BestHeart = new(PartnerCardRequest.BestOf, Suit.Hearts);
  private static readonly PartnerAsk BestCard = new(PartnerCardRequest.BestCard, null);
  private static readonly PartnerAsk Skip = new(PartnerCardRequest.Skip, null);

  private static readonly Card NineOfDiamonds = Card.Parse("9D"), TenOfClubs = Card.Parse("10C"), AceOfSpades = Card.Parse("AS");

  private readonly SwapChoice _swap = new();

  /// <summary>Ana's view, about to ask.</summary>
  private static TableView Asking(Words? words = null) =>
    TableView.For(HossSwap(["JS", "JC", "KS", "QS", "AH", "9D"]), Ana, words ?? Words.English);

  /// <summary>Cy's view, asked for the best spade.</summary>
  private static TableView Giving(Words? words = null) =>
    TableView.For(HossSwap(["AS", "9S", "QH", "AD", "KD", "10C"], BestSpade), Cy, words ?? Words.English);

  [Fact]
  public void WaitForACardToGiveUp()
  {
    _swap.TakesCards(Asking()).Should().BeTrue();
    _swap.CardIn(Asking()).Should().BeNull("nothing is suggested to the lone player");
    _swap.ToSend(Asking()).Should().BeNull();
    _swap.StatusOf(Asking()).Should().BeNull("the table's own banner asks for the card");
    _swap.AskLabel(Asking()).Should().Be("ASK FOR BEST ♠︎ & GIVE UP A CARD");
  }

  [Fact]
  public void AskForTheBestTrumpUnlessTheyChooseOtherwise()
  {
    _swap.ChooseCard(NineOfDiamonds);

    _swap.ChosenAsk.Should().BeNull();
    _swap.ToSend(Asking()).Should().Be(new SwapAsk(BestSpade, NineOfDiamonds));
    _swap.AskLabel(Asking()).Should().Be("ASK FOR BEST ♠︎ & GIVE UP 9♦︎");
    _swap.TagOf(Asking(), NineOfDiamonds).Should().Be("GIVE UP");
    _swap.TagOf(Asking(), Card.Parse("AH")).Should().BeNull();
  }

  [Fact]
  public void KeepTheCardWhenTheAskChanges()
  {
    _swap.ChooseCard(NineOfDiamonds);

    _swap.ChooseAsk(BestHeart);
    _swap.ToSend(Asking()).Should().Be(new SwapAsk(BestHeart, NineOfDiamonds));

    _swap.ChooseAsk(BestCard);
    _swap.ToSend(Asking()).Should().Be(new SwapAsk(BestCard, NineOfDiamonds));
    _swap.AskLabel(Asking()).Should().Be("ASK FOR BEST CARD & GIVE UP 9♦︎");
  }

  [Fact]
  public void GiveNothingUpOnASkip()
  {
    _swap.ChooseCard(NineOfDiamonds);

    _swap.ChooseAsk(Skip);

    _swap.ToSend(Asking()).Should().Be(new SwapAsk(Skip, null));
    _swap.TakesCards(Asking()).Should().BeFalse();
    _swap.CardIn(Asking()).Should().BeNull();
    _swap.TagOf(Asking(), NineOfDiamonds).Should().BeNull();
    _swap.StatusOf(Asking()).Should().Be("NO SWAP · PLAY YOUR 6");
    _swap.AskLabel(Asking()).Should().Be("NO SWAP · PLAY MY 6");
  }

  [Fact]
  public void RememberTheCardWhenTheSkipIsTakenBack()
  {
    _swap.ChooseCard(NineOfDiamonds);
    _swap.ChooseAsk(Skip);

    _swap.ChooseAsk(null);

    _swap.ToSend(Asking()).Should().Be(new SwapAsk(BestSpade, NineOfDiamonds));
  }

  [Fact]
  public void LetGoOfTheCardOnASecondTap()
  {
    _swap.ChooseCard(NineOfDiamonds);

    _swap.ChooseCard(null);

    _swap.ToSend(Asking()).Should().BeNull();
  }

  [Fact]
  public void ForgetACardThatIsNotInTheHand()
  {
    _swap.ChooseCard(TenOfClubs);

    _swap.CardIn(Asking()).Should().BeNull();
    _swap.ToSend(Asking()).Should().BeNull();
  }

  [Fact]
  public void SuggestThePartnersBestMatch()
  {
    _swap.TakesCards(Giving()).Should().BeTrue();
    _swap.CardIn(Giving()).Should().Be(AceOfSpades);
    _swap.TagOf(Giving(), AceOfSpades).Should().Be("BEST ♠︎");
    _swap.GiveLabel(Giving()).Should().Be("GIVE A♠︎ TO ANA");
  }

  [Fact]
  public void LetThePartnerGiveAnotherCardWithTheSuggestionStillMarked()
  {
    _swap.ChooseCard(TenOfClubs);

    _swap.CardIn(Giving()).Should().Be(TenOfClubs);
    _swap.GiveLabel(Giving()).Should().Be("GIVE 10♣︎ TO ANA");
    _swap.TagOf(Giving(), AceOfSpades).Should().Be("BEST ♠︎");
    _swap.TagOf(Giving(), TenOfClubs).Should().BeNull();
  }

  [Fact]
  public void AskThePartnerToPickWhenNothingMatches()
  {
    var nothingAsked = TableView.For(HossSwap(["AH", "KD"], BestSpade), Cy);

    _swap.CardIn(nothingAsked).Should().BeNull();
    _swap.GiveLabel(nothingAsked).Should().Be("GIVE A CARD TO ANA");
  }

  [Fact]
  public void StayOutOfTheDefendersHand()
  {
    var defending = TableView.For(HossSwap(["KH", "9C"], BestSpade), Ben);

    _swap.TakesCards(defending).Should().BeFalse();
    _swap.CardIn(defending).Should().BeNull();
    _swap.TagOf(defending, Card.Parse("KH")).Should().BeNull();
    _swap.StatusOf(defending).Should().BeNull();
  }

  [Fact]
  public void StartAfreshOnceTheServerTookTheAsk()
  {
    _swap.ChooseAsk(BestHeart);
    _swap.ChooseCard(NineOfDiamonds);

    _swap.Asked();

    _swap.ChosenAsk.Should().BeNull();
    _swap.CardIn(Asking()).Should().BeNull();
  }

  [Fact]
  public void GoBackToTheSuggestionOnceTheServerTookTheCard()
  {
    _swap.ChooseCard(TenOfClubs);

    _swap.Given();

    _swap.CardIn(Giving()).Should().Be(AceOfSpades);
  }

  [Fact]
  public void SpeakTheTablesLanguage()
  {
    var asking = Asking(Words.Spanish);
    var giving = Giving(Words.Spanish);

    _swap.GiveLabel(giving).Should().Be(giving.W.Give("A♠︎", "ANA"));
    _swap.ChooseCard(NineOfDiamonds);
    _swap.TagOf(asking, NineOfDiamonds).Should().Be("DEJAR");
    _swap.ChooseAsk(Skip);
    _swap.StatusOf(asking).Should().Be("SIN CAMBIO · JUEGA TUS 6");
    _swap.AskLabel(asking).Should().Be("SIN CAMBIO · JUEGO MIS 6");
  }
}
