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
}
