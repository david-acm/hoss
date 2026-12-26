using Hoss.Domain;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Components;

public sealed class HandShould : UiTest
{
  private Card? _selected;
  private Card? _played;

  private IRenderedComponent<Hand> Mine(bool myTurn = true, bool guided = false) => Render<Hand>(p => p
    .Add(h => h.Cards, Cards("10S", "AH", "KS", "JD", "JH"))
    .Add(h => h.Trump, Suit.Hearts)
    .Add(h => h.Playable, myTurn ? Cards("KS", "10S").ToHashSet() : null)
    .Add(h => h.Guided, guided)
    .Add(h => h.Hint, "Follow ♠")
    .Add(h => h.Selected, _selected)
    .Add(h => h.SelectedChanged, (Card? c) => _selected = c)
    .Add(h => h.OnPlay, (Card c) => _played = c));

  /// <summary>Before your turn, spades led: the same hand, to choose from.</summary>
  private IRenderedComponent<Hand> Early(string[]? choosable = null, bool guided = false) => Render<Hand>(p => p
    .Add(h => h.Cards, Cards("10S", "AH", "KS", "JD", "JH"))
    .Add(h => h.Trump, Suit.Hearts)
    .Add(h => h.Playable, Cards(choosable ?? ["KS", "10S"]).ToHashSet())
    .Add(h => h.Early, true)
    .Add(h => h.Guided, guided)
    .Add(h => h.Hint, "Follow ♠")
    .Add(h => h.Selected, _selected)
    .Add(h => h.SelectedChanged, (Card? c) => _selected = c)
    .Add(h => h.OnPlay, (Card c) => _played = c));

  private static string[] Order(IRenderedComponent<Hand> cut) =>
    [.. cut.FindAll("[data-testid^=card-]").Select(c => c.GetAttribute("data-testid")!["card-".Length..])];

  [Fact]
  public void LayTheCardsOutTrumpFirstWithBothBars()
  {
    Order(Mine()).Should().Equal("JH", "JD", "AH", "KS", "10S");
  }

  [Fact]
  public void SelectAPlayableCardOnTheFirstTap()
  {
    var cut = Mine();

    cut.Find("[data-testid=card-KS]").Click();

    _selected.Should().Be(Card.Parse("KS"));
    _played.Should().BeNull();
  }

  [Fact]
  public void PlayTheSelectedCardOnASecondTap()
  {
    _selected = Card.Parse("KS");
    var cut = Mine();

    cut.Find("[data-testid=card-KS]").ClassList.Should().Contain("state-selected");
    cut.Find("[data-testid=card-KS]").Click();

    _played.Should().Be(Card.Parse("KS"));
  }

  [Fact]
  public void HintInsteadOfPlayingACardThatCantBePlayed()
  {
    var cut = Mine();

    cut.Find("[data-testid=card-AH]").Click();

    cut.Find("[data-testid=card-AH] [data-testid=card-hint]").TextContent.Should().Be("Follow ♠");
    cut.Find("[data-testid=card-AH]").ClassList.Should().Contain("state-unplayable");
    (_selected, _played).Should().Be((null, null));
  }

  [Fact]
  public void FadeAndLockCardsThatCantBePlayedInGuidedMode()
  {
    var cut = Mine(guided: true);

    cut.Find("[data-testid=card-AH]").Click();

    cut.Find("[data-testid=card-AH]").ClassList.Should().Contain("state-locked");
    cut.FindAll("[data-testid=card-hint]").Should().BeEmpty();
    (_selected, _played).Should().Be((null, null));
  }

  [Fact]
  public void TakeNoTapsWhileItIsSomeoneElsesTurn()
  {
    var cut = Mine(myTurn: false);

    cut.FindAll("button").Should().BeEmpty();
    cut.FindAll(".state-unplayable, .state-locked").Should().BeEmpty();
  }

  [Fact]
  public void ChooseACardBeforeYourTurnAndLetItGoOnASecondTap()
  {
    var cut = Early();
    cut.Find("[data-testid=card-KS]").Click();
    _selected.Should().Be(Card.Parse("KS"));

    cut = Early();
    cut.Find("[data-testid=card-KS]").ClassList.Should().Contain("state-selected");
    cut.Find("[data-testid=card-KS]").Click();

    _selected.Should().BeNull();
    _played.Should().BeNull("before your turn a tap never plays a card");
  }

  [Fact]
  public void NotMarkTheHandAsYourMoveBeforeYourTurn()
  {
    Early().Find("[data-testid=hand]").ClassList.Should().NotContain("active");
    Mine().Find("[data-testid=hand]").ClassList.Should().Contain("active");
  }

  [Fact]
  public void GrayOutBeforeYourTurnTheCardsThatWontFollow()
  {
    var cut = Early();

    cut.FindAll(".state-unplayable").Select(c => c.GetAttribute("data-testid")).Should().Equal("card-JH", "card-JD", "card-AH");
    cut.Find("[data-testid=card-AH]").Click();
    cut.Find("[data-testid=card-AH] [data-testid=card-hint]").TextContent.Should().Be("Follow ♠");
    _selected.Should().BeNull();
    Early(guided: true).FindAll(".state-locked").Should().HaveCount(3, "guided mode locks them, as on your turn");
  }

  [Fact]
  public void ReadOutAChoiceBeforeYourTurnAsAChoice()
  {
    _selected = Card.Parse("KS");
    var cut = Early();

    cut.Find("[data-testid=card-KS]").GetAttribute("aria-label").Should().Be("King of spades, chosen for your turn");
    cut.Find("[data-testid=card-10S]").GetAttribute("aria-label").Should().Be("Ten of spades, you can choose it for your turn");
    cut.Find("[data-testid=card-AH]").GetAttribute("aria-label").Should().Contain("not playable now");
  }

  [Theory]
  [InlineData(false, 1)]
  [InlineData(true, 0)]   // guided mode shows a lock instead of the hint
  public void SayWhyTheCardYouChoseWasDropped(bool guided, int hints)
  {
    _selected = Card.Parse("AH");
    var cut = Early(choosable: ["10S", "AH", "KS", "JD", "JH"], guided);
    cut.Find("[data-testid=card-AH]").ClassList.Should().Contain("state-selected");

    // Spades are led: the page drops the choice and the hand gets the cards that follow.
    cut.Render(p => p.Add(h => h.Playable, Cards("KS", "10S").ToHashSet()).Add(h => h.Selected, (Card?)null));

    cut.Find("[data-testid=card-AH]").ClassList.Should().NotContain("state-selected");
    cut.FindAll("[data-testid=card-AH] [data-testid=card-hint]").Should().HaveCount(hints);

    // The trick is over and nothing is ruled out any more: the hint goes.
    cut.Render(p => p.Add(h => h.Playable, Cards("10S", "AH", "KS", "JD", "JH").ToHashSet()));
    cut.FindAll("[data-testid=card-hint]").Should().BeEmpty();
  }

  [Theory]
  [InlineData(true, "Ace of hearts is back in your hand. Follow ♠")]
  [InlineData(false, "")]   // standard mode's hint over the card is announced itself
  public void TellAScreenReaderInGuidedModeThatTheCardYouChoseWentBack(bool guided, string said)
  {
    _selected = Card.Parse("AH");
    var cut = Early(choosable: ["10S", "AH", "KS", "JD", "JH"], guided);
    var status = cut.Find("[data-testid=hand] [data-testid=hand-says]");
    status.GetAttribute("role").Should().Be("status", "it is on the page before it speaks, or it is not announced");
    status.TextContent.Should().BeEmpty();

    cut.Render(p => p.Add(h => h.Playable, Cards("KS", "10S").ToHashSet()).Add(h => h.Selected, (Card?)null));
    cut.Find("[data-testid=hand-says]").TextContent.Should().Be(said);

    cut.Find("[data-testid=card-KS]").Click();
    cut.Find("[data-testid=hand-says]").TextContent.Should().BeEmpty("the next choice takes it away");
  }

  [Fact]
  public void AskForAnotherTapOverTheSelectedCard()
  {
    _selected = Card.Parse("KS");

    var cut = Mine();
    cut.FindAll("[data-testid=card-hint]").Should().BeEmpty();
    cut.Render(p => p.Add(h => h.TapAgain, true));

    cut.Find("[data-testid=card-KS] [data-testid=card-hint]").TextContent.Should().Be("Tap again");
    cut.FindAll("[data-testid=card-hint]").Should().ContainSingle();
  }
}
