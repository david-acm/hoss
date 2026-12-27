using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Table;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Table;

/// <summary>
/// The card a player has chosen for the trick, without a page. Ana (seat 0) holds J♥ J♦ A♥ K♠ 10♠ with hearts trump. How it
/// looks and what reaches the server are EarlyPickShould's and GameShould's.
/// </summary>
public sealed class CardChoiceShould
{
  private const int Ana = 1;

  private static readonly string[] Hand = ["JH", "JD", "AH", "KS", "10S"];

  private static readonly Card KingOfSpades = Card.Parse("KS"), TenOfSpades = Card.Parse("10S"), AceOfHearts = Card.Parse("AH");

  private static readonly DateTimeOffset Noon = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);

  private readonly CardChoice _choice = new();

  private static TableView Seen(GameResponse game) => TableView.For(game, Ana);

  /// <summary>Ben is to lead: nothing is ruled out.</summary>
  private static TableView BeforeTheLead() => Seen(Playing(Hand, current: 1, leader: 1, plays: []));

  /// <summary>Ben led Q♠ and Cy is to play: Ana will have to follow with K♠ or 10♠.</summary>
  private static TableView SpadesLed(int hand = 9) => Seen(Playing(Hand, current: 2, leader: 1, plays: [(1, "QS")]) with { HandNumber = hand });

  private static TableView AnasTurn() => Seen(AnasTurnToFollowSpades());

  /// <summary>Ana chose K♠ while Cy was to play, and it became her turn at noon.</summary>
  private void ChooseTheKingJustBeforeTheTurn()
  {
    _choice.Choose(SpadesLed(), KingOfSpades);
    _choice.Follow(SpadesLed(), AnasTurn(), Noon);
  }

  private static DateTimeOffset After(int milliseconds) => Noon.AddMilliseconds(milliseconds);

  [Fact]
  public void StartWithNothingChosen()
  {
    _choice.CardIn(AnasTurn()).Should().BeNull();
    _choice.ToPlay(AnasTurn()).Should().BeNull();
    _choice.TapAgain.Should().BeFalse();
  }

  [Fact]
  public void PlayTheCardChosenOnYourTurn()
  {
    _choice.Choose(AnasTurn(), KingOfSpades);

    _choice.CardIn(AnasTurn()).Should().Be(KingOfSpades);
    _choice.ToPlay(AnasTurn()).Should().Be(KingOfSpades);
  }

  [Fact]
  public void HoldACardChosenEarlyUntilTheTurnComes()
  {
    _choice.Choose(SpadesLed(), KingOfSpades);

    _choice.CardIn(SpadesLed()).Should().Be(KingOfSpades);
    _choice.ToPlay(SpadesLed()).Should().BeNull("it is Cy's turn");

    _choice.Follow(SpadesLed(), AnasTurn(), Noon);
    _choice.ToPlay(AnasTurn()).Should().Be(KingOfSpades);
  }

  [Fact]
  public void SwitchToAnotherCardOrLetItGo()
  {
    _choice.Choose(SpadesLed(), KingOfSpades);

    _choice.Choose(SpadesLed(), TenOfSpades);
    _choice.CardIn(SpadesLed()).Should().Be(TenOfSpades);

    _choice.Choose(SpadesLed(), null);
    _choice.CardIn(SpadesLed()).Should().BeNull();
  }

  [Fact]
  public void KeepTheChoiceWhenTheSuitLedAllowsIt()
  {
    _choice.Choose(BeforeTheLead(), KingOfSpades);

    _choice.Follow(BeforeTheLead(), SpadesLed(), Noon);

    _choice.CardIn(SpadesLed()).Should().Be(KingOfSpades);
  }

  [Fact]
  public void DropForGoodAChoiceTheSuitLedRulesOut()
  {
    _choice.Choose(BeforeTheLead(), AceOfHearts);

    _choice.Follow(BeforeTheLead(), SpadesLed(), Noon);

    _choice.CardIn(SpadesLed()).Should().BeNull();
    _choice.CardIn(BeforeTheLead()).Should().BeNull("a dropped card never comes back by itself");
  }

  [Fact]
  public void ForgetTheChoiceWithTheNextHand()
  {
    _choice.Choose(SpadesLed(), KingOfSpades);

    _choice.Follow(SpadesLed(), SpadesLed(hand: 10), Noon);

    _choice.CardIn(SpadesLed(hand: 10)).Should().BeNull("K♠ in the next hand is not the K♠ chosen in this one");
  }

  [Fact]
  public void ForgetTheChoiceWhenTheTableIsGoneOrOpenedAfresh()
  {
    _choice.Choose(SpadesLed(), KingOfSpades);
    _choice.Follow(SpadesLed(), null, Noon);
    _choice.CardIn(SpadesLed()).Should().BeNull("the table is gone");

    _choice.Choose(SpadesLed(), KingOfSpades);
    _choice.Follow(null, SpadesLed(), Noon);
    _choice.CardIn(SpadesLed()).Should().BeNull("another table, or another seat, opened");
  }

  [Theory]
  [InlineData(0, false)]
  [InlineData(499, false)]
  [InlineData(500, true)]
  public void PlayAnEarlyChoiceByATapOnlyOnceTheTurnHasSettled(int milliseconds, bool plays)
  {
    ChooseTheKingJustBeforeTheTurn();

    _choice.TapPlays(After(milliseconds)).Should().Be(plays);

    _choice.TapAgain.Should().Be(!plays);
    _choice.ToPlay(AnasTurn()).Should().Be(KingOfSpades, "the tap undoes nothing, and PLAY never waits");
  }

  [Fact]
  public void PlayOnTheTapItAskedFor()
  {
    ChooseTheKingJustBeforeTheTurn();
    _choice.TapPlays(After(200)).Should().BeFalse();

    _choice.TapPlays(After(600)).Should().BeTrue();

    _choice.TapAgain.Should().BeFalse();
  }

  [Fact]
  public void CountFromTheMomentTheTurnCameHoweverOftenTheTableIsRead()
  {
    ChooseTheKingJustBeforeTheTurn();

    _choice.Follow(AnasTurn(), AnasTurn(), After(400));

    _choice.TapPlays(After(500)).Should().BeTrue();
  }

  [Fact]
  public void KeepAskingForAnotherTapWhileTheTableIsReadAgain()
  {
    ChooseTheKingJustBeforeTheTurn();
    _choice.TapPlays(After(100)).Should().BeFalse();

    _choice.Follow(AnasTurn(), AnasTurn(), After(200));

    _choice.TapAgain.Should().BeTrue();
    _choice.TapPlays(After(300)).Should().BeFalse();
  }

  [Fact]
  public void SettleEveryTurnAnew()
  {
    _choice.Follow(SpadesLed(), AnasTurn(), Noon);
    _choice.Follow(AnasTurn(), SpadesLed(), After(5_000));
    _choice.Choose(SpadesLed(), KingOfSpades);

    _choice.Follow(SpadesLed(), AnasTurn(), After(9_000));

    _choice.TapPlays(After(9_200)).Should().BeFalse("this turn has only just come");
    _choice.TapPlays(After(9_500)).Should().BeTrue();
  }

  [Fact]
  public void PlayACardChosenOnYourTurnWithASecondTapAtOnce()
  {
    _choice.Follow(SpadesLed(), AnasTurn(), Noon);
    _choice.Choose(AnasTurn(), KingOfSpades);

    _choice.TapPlays(Noon).Should().BeTrue("both taps were made on Ana's turn");
  }

  [Fact]
  public void StopAskingForAnotherTapOnceAnotherCardIsChosen()
  {
    ChooseTheKingJustBeforeTheTurn();
    _choice.TapPlays(After(100)).Should().BeFalse();

    _choice.Choose(AnasTurn(), TenOfSpades);

    _choice.TapAgain.Should().BeFalse();
    _choice.TapPlays(After(150)).Should().BeTrue("this card was chosen on Ana's turn");
  }

  [Fact]
  public void HoldNothingOnceTheCardWasSent()
  {
    ChooseTheKingJustBeforeTheTurn();
    _choice.TapPlays(After(100)).Should().BeFalse();

    _choice.LetGo();

    _choice.CardIn(AnasTurn()).Should().BeNull();
    _choice.TapAgain.Should().BeFalse();
  }
}
