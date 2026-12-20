using Microsoft.Extensions.DependencyInjection;
using Hoss.Ui;
using Hoss.Domain;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

public sealed class PlayingCardShould : UiTest
{
  private IRenderedComponent<PlayingCard> Card(string card, Suit? trump = null, CardState state = CardState.Normal,
    bool clickable = false, Action<ComponentParameterCollectionBuilder<PlayingCard>>? more = null) =>
    Render<PlayingCard>(p =>
    {
      p.Add(c => c.Card, Hoss.Domain.Card.Parse(card)).Add(c => c.Trump, trump).Add(c => c.State, state);
      if (clickable)
        p.Add(c => c.OnClick, (Card _) => { });
      more?.Invoke(p);
    });

  [Fact]
  public void ShowTheRankAndNameTheCardForScreenReaders()
  {
    var cut = Card("KS");

    cut.Find(".rank").TextContent.Should().Be("K");
    cut.Find("[data-testid=card-KS]").GetAttribute("aria-label").Should().Be("King of spades");
    cut.Find("[data-testid=card-KS]").ClassList.Should().Contain("suit-black");
  }

  [Theory]
  [InlineData("JH", "R", "Jack of hearts, right bar, trump")]
  [InlineData("JD", "L", "Jack of diamonds, left bar, trump")]
  public void BadgeTheBarsOnceTrumpIsNamed(string card, string badge, string label)
  {
    var cut = Card(card, Suit.Hearts);

    cut.Find("[data-testid=bar]").TextContent.Should().Be(badge);
    cut.Find($"[data-testid=card-{card}]").GetAttribute("aria-label").Should().Be(label);
  }

  [Fact]
  public void ShowNoBarBeforeTrumpIsNamed()
  {
    Card("JD").FindAll("[data-testid=bar]").Should().BeEmpty();
  }

  [Theory]
  [InlineData(CardState.Normal, "state-normal", "King of spades, playable")]
  [InlineData(CardState.Selected, "state-selected", "King of spades, selected")]
  [InlineData(CardState.Unplayable, "state-unplayable", "King of spades, not playable now")]
  [InlineData(CardState.Locked, "state-locked", "King of spades, not playable")]
  public void DrawEachStateAndSayIt(CardState state, string css, string label)
  {
    var card = Card("KS", state: state, clickable: true).Find("button[data-testid=card-KS]");

    card.ClassList.Should().Contain(css);
    card.GetAttribute("aria-label").Should().Be(label);
  }

  [Fact]
  public void LockGuidedCardsForAssistiveTechnologyToo()
  {
    var cut = Card("AH", state: CardState.Locked, clickable: true);

    cut.Find("button").GetAttribute("aria-disabled").Should().Be("true");
    cut.FindAll(".lock").Should().ContainSingle();
  }

  [Fact]
  public void RingAndTagTheWinningCard()
  {
    var cut = Card("AS", more: p => p.Add(c => c.Winning, true).Add(c => c.Tag, "HIGH"));

    cut.Find("[data-testid=card-AS]").ClassList.Should().Contain("winning");
    cut.Find("[data-testid=card-tag]").TextContent.Should().Be("HIGH");
  }

  [Fact]
  public void AnnounceAHintAboveTheCard()
  {
    var hint = Card("AH", state: CardState.Unplayable, clickable: true, more: p => p.Add(c => c.Hint, "Follow ♠")).Find("[data-testid=card-hint]");

    hint.TextContent.Should().Be("Follow ♠");
    hint.GetAttribute("role").Should().Be("status");
  }

  [Fact]
  public void BeAButtonOnlyWhenItTakesTaps()
  {
    Card("KS").FindAll("button").Should().BeEmpty();
    Card("KS", clickable: true).FindAll("button").Should().ContainSingle();
  }

  [Fact]
  public void SayWhichCardWasTapped()
  {
    Card? tapped = null;
    var cut = Render<PlayingCard>(p => p.Add(c => c.Card, Hoss.Domain.Card.Parse("10S")).Add(c => c.OnClick, (Card c) => tapped = c));

    cut.Find("button").Click();

    tapped.Should().Be(Hoss.Domain.Card.Parse("10S"));
  }

  [Fact]
  public void LieFaceDownWithoutACard()
  {
    var cut = Render<PlayingCard>();

    cut.Find("[data-testid=card-back]").GetAttribute("aria-hidden").Should().Be("true");
    cut.FindAll(".rank").Should().BeEmpty();
  }

  [Fact]
  public void NotShowSupporterBackOrReadStorageWhenTipJarIsOff()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = false });
    JSInterop.Setup<string?>("localStorage.getItem", SupporterMemory.StorageKey).SetResult("true");

    var cut = Render<PlayingCard>();

    cut.Find("[data-testid=card-back]").ClassList.Should().NotContain("supporter");
    JSInterop.Invocations.Should().NotContain(i => i.Identifier == "localStorage.getItem");
  }

  [Fact]
  public void ReadSupporterStorageOnlyOnceAcrossMultipleFaceDownCards()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    JSInterop.Setup<string?>("localStorage.getItem", SupporterMemory.StorageKey).SetResult("true");

    var first = Render<PlayingCard>();
    var second = Render<PlayingCard>();
    var third = Render<PlayingCard>();

    first.WaitForAssertion(() => first.Find("[data-testid=card-back]").ClassList.Should().Contain("supporter"));
    second.WaitForAssertion(() => second.Find("[data-testid=card-back]").ClassList.Should().Contain("supporter"));
    third.WaitForAssertion(() => third.Find("[data-testid=card-back]").ClassList.Should().Contain("supporter"));
    JSInterop.Invocations.Count(i => i.Identifier == "localStorage.getItem"
      && i.Arguments.Count == 1 && (string?)i.Arguments[0] == SupporterMemory.StorageKey).Should().Be(1);
  }

  [Fact]
  public async Task SwitchAFaceDownCardToTheSupporterBackWhenATipCompletes()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    var cut = Render<PlayingCard>();
    cut.Find("[data-testid=card-back]").ClassList.Should().NotContain("supporter");

    await cut.InvokeAsync(() => Services.GetRequiredService<SupporterMemory>().ThankAsync());

    cut.WaitForAssertion(() => cut.Find("[data-testid=card-back]").ClassList.Should().Contain("supporter"));
  }
}
