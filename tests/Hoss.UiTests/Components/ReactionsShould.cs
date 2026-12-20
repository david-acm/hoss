using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Components;
using Hoss.Ui.Pages;
using Hoss.Features.GetFeatures;
using Hoss.Features.QuickReactions;
using Hoss.Ui.Table;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Components;

/// <summary>The bubbles on the table: one by a seat, or a burst in the centre; read out once; switched in the sheet.</summary>
public sealed class ReactionsShould : UiTest
{
  private const int Ana = 1;

  private static GameResponse BeforeHoss => Dealt(GameStage.Bidding, dealer: 3, current: 0);

  /// <summary>Ana goes Hoss: Ben (on her left) answers it.</summary>
  private static GameResponse AfterHoss => BeforeHoss with { CurrentSeat = 3, Bids = [new(Ana, 0, Bid.Hoss)] };

  private IRenderedComponent<ReactionBubble> Bubble(Reaction reaction, SeatPosition? spot, string? speaker = null, bool leaving = false) =>
    Render<ReactionBubble>(p => p
      .Add(b => b.Reaction, reaction)
      .Add(b => b.Spot, spot)
      .Add(b => b.Speaker, speaker)
      .Add(b => b.Leaving, leaving));

  private IRenderedComponent<TableReactions> Layer(GameResponse game) =>
    Render<TableReactions>(p => p.Add(r => r.View, TableView.For(game, Ana)));

  [Fact]
  public void SpeakFromTheSeatInItsMood()
  {
    var bubble = Bubble(new(ReactionKind.TrickWon, 1, ReactionMood.Cheer, "Aha!"), SeatPosition.Left, "Ben")
      .Find("[data-testid=reaction]");

    bubble.ClassList.Should().Contain(["reaction", "seat", "left", "cheer"]).And.NotContain("aside");
    bubble.GetAttribute("data-spot").Should().Be("left");
    bubble.GetAttribute("data-kind").Should().Be("TrickWon");
    bubble.QuerySelector(".words")!.TextContent.Should().Be("Aha!");
    TextOf(bubble).Should().Be("Ben: Aha!", "a screen reader hears who said it");
  }

  [Fact]
  public void BurstOutInTheCentreForBigMoments()
  {
    var bubble = Bubble(new(ReactionKind.Set, null, ReactionMood.Groan, "Ouch!"), spot: null).Find("[data-testid=reaction]");

    bubble.ClassList.Should().Contain(["reaction", "burst", "groan"]);
    bubble.ClassList.Should().NotContain("seat");
    bubble.GetAttribute("data-spot").Should().Be("centre");
    TextOf(bubble).Should().Be("Ouch!");
  }

  [Fact]
  public void LiftAHandEndBurstClearOfTheSummary()
  {
    Bubble(new(ReactionKind.Set, null, ReactionMood.Groan, "Ouch!"), spot: null)
      .Find("[data-testid=reaction]").ClassList.Should().Contain("high");
    Bubble(new(ReactionKind.DoubleHoss, null, ReactionMood.Wow, "Showdown!"), spot: null)
      .Find("[data-testid=reaction]").ClassList.Should().NotContain("high");
  }

  [Fact]
  public void DrawTheSuitLedInTheBodyFace()
  {
    var bubble = Bubble(new(ReactionKind.Void, 1, ReactionMood.Tease, VoidWords.For(Suit.Hearts).Shouts[0]), SeatPosition.Left, "Ben")
      .Find("[data-testid=reaction]");

    bubble.GetAttribute("data-kind").Should().Be("Void");
    bubble.ClassList.Should().Contain("aside", "said mid-trick, it keeps beside the cards on the felt");
    bubble.QuerySelector(".words .suit-glyph")!.TextContent.Should().Be(CardText.Symbol(Suit.Hearts),
      "the display faces have no suit glyphs (SuitText)");
    bubble.QuerySelector(".words")!.TextContent.Should().Be($"I don't have a {CardText.Symbol(Suit.Hearts)}!");
    TextOf(bubble).Should().Be($"Ben: I don't have a {CardText.Symbol(Suit.Hearts)}!");
  }

  [Fact]
  public void ShowTheSeatThatTrumpsItHasNoneOfTheSuitLed()
  {
    var before = Playing(hand: ["KS"], current: 2, leader: 1, plays: [(1, "QS")]);
    var layer = Layer(before);

    layer.Render(p => p.Add(r => r.View, TableView.For(Playing(hand: ["KS"], current: 3, leader: 1, plays: [(1, "QS"), (2, "10H")]), Ana)));

    var bubble = layer.Find("[data-testid=reaction]");
    (bubble.GetAttribute("data-kind"), bubble.GetAttribute("data-spot")).Should().Be(("Void", "top"));
    bubble.QuerySelector(".suit-glyph")!.TextContent.Should().Be(CardText.Symbol(Suit.Spades));
  }

  [Fact]
  public void ShowAnEmojiAloneBigAndNameItInWords()
  {
    var bubble = Bubble(new(ReactionKind.TrickWon, 1, ReactionMood.Cheer, Shout.Only("😎", "Too cool!")), SeatPosition.Left, "Ben")
      .Find("[data-testid=reaction]");

    bubble.ClassList.Should().Contain("solo");
    var words = bubble.QuerySelector(".words")!;
    words.TextContent.Should().Be("😎");
    (words.GetAttribute("role"), words.GetAttribute("aria-label")).Should().Be(("img", "Too cool!"));
    bubble.QuerySelector(".sr")!.TextContent.Should().Be("Ben: ", "the reader says \"Ben: Too cool!\"");
  }

  [Fact]
  public void HideTheEmojiAfterTheWordsFromScreenReaders()
  {
    var bubble = Bubble(new(ReactionKind.TrickWon, 1, ReactionMood.Cheer, Shout.Say("Told you so!", "😏")), SeatPosition.Left)
      .Find("[data-testid=reaction]");

    bubble.ClassList.Should().NotContain("solo");
    var emoji = bubble.QuerySelector(".words .emoji")!;
    (emoji.TextContent, emoji.GetAttribute("aria-hidden")).Should().Be(("😏", "true"));
    bubble.QuerySelector(".words")!.TextContent.Should().Be("Told you so!\u2060😏", "a word joiner keeps the emoji on the words' line");
  }

  [Fact]
  public void DrawPlainWordsWithoutAnEmoji()
  {
    var bubble = Bubble(new(ReactionKind.TrickWon, 1, ReactionMood.Cheer, "Aha!"), SeatPosition.Left).Find("[data-testid=reaction]");

    bubble.ClassList.Should().NotContain("solo");
    bubble.QuerySelector(".emoji").Should().BeNull();
    bubble.QuerySelector(".words")!.HasAttribute("role").Should().BeFalse();
  }

  [Fact]
  public void MarkABubbleThatIsFadingOut()
  {
    Bubble(new(ReactionKind.TrickWon, 1, ReactionMood.Cheer, "Aha!"), SeatPosition.Left, leaving: true)
      .Find("[data-testid=reaction]").ClassList.Should().Contain("leaving");
  }

  [Fact]
  public void StayQuietOnTheFirstLook()
  {
    var layer = Layer(AfterHoss);

    layer.FindAll("[data-testid=reaction]").Should().BeEmpty();
    layer.Find("[data-testid=reactions]").GetAttribute("aria-live").Should().Be("polite");
  }

  [Fact]
  public void PopABubbleBySeatWhenTheTableChanges()
  {
    var layer = Layer(BeforeHoss);

    layer.Render(p => p.Add(r => r.View, TableView.For(AfterHoss, Ana)));

    var bubble = layer.Find("[data-testid=reaction]");
    (bubble.GetAttribute("data-spot"), bubble.GetAttribute("data-kind")).Should().Be(("left", "HossCalled"));
    HossWords.Opponent.Words.Select(Squeeze).Should().Contain(Squeeze(bubble.QuerySelector(".words")!.TextContent));
    TextOf(bubble).Should().StartWith("Ben:");
  }

  [Fact]
  public void SayTheSpanishWordsAtASpanishTable()
  {
    var layer = Render<TableReactions>(p => p.Add(r => r.View, TableView.For(BeforeHoss, Ana, Words.Spanish)));

    layer.Render(p => p.Add(r => r.View, TableView.For(AfterHoss, Ana, Words.Spanish)));

    SpanishShouts.Of(HossWords.Opponent).Words.Select(Squeeze).Should()
      .Contain(Squeeze(layer.Find("[data-testid=reaction] .words").TextContent));
  }

  [Fact]
  public void PopAQuickReactionInSpanishAtASpanishTable()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.QuickReactions] = true });
    var layer = Render<TableReactions>(p => p.Add(r => r.View, TableView.For(BeforeHoss, Ana, Words.Spanish)));

    layer.InvokeAsync(() => layer.Instance.Quick(new ReactionSent(BeforeHoss.GameId, 1, QuickReactions.SorryPartner)));

    layer.WaitForAssertion(() => layer.Find("[data-testid=reaction] .words").TextContent.Should().Be("Perdón, pareja"));
  }

  [Fact]
  public void SayNothingNewWhenTheSameGameIsDrawnAgain()
  {
    var layer = Layer(BeforeHoss);
    layer.Render(p => p.Add(r => r.View, TableView.For(AfterHoss, Ana)));
    var first = layer.Find("[data-testid=reaction]").GetAttribute("data-id");

    layer.Render(p => p.Add(r => r.View, TableView.For(AfterHoss, Ana)));

    layer.FindAll("[data-testid=reaction]").Should().ContainSingle().Which.GetAttribute("data-id").Should().Be(first);
  }

  [Fact]
  public void StayQuietWhenSwitchedOff()
  {
    Settings.SetReactions(false);
    var layer = Layer(BeforeHoss);

    layer.Render(p => p.Add(r => r.View, TableView.For(AfterHoss, Ana)));

    layer.FindAll("[data-testid=reaction]").Should().BeEmpty();
  }

  [Fact]
  public void HaveReactionsOnUntilSwitchedOffInTheSheet()
  {
    var sheet = Render<SettingsSheet>(p => p.Add(s => s.Open, true));
    var toggle = sheet.Find("[data-testid=switch-reactions]");
    toggle.GetAttribute("role").Should().Be("switch");
    toggle.GetAttribute("aria-checked").Should().Be("true");

    toggle.Click();

    Settings.Reactions.Should().BeFalse();
    sheet.Find("[data-testid=switch-reactions]").GetAttribute("aria-checked").Should().Be("false");
  }

  [Fact]
  public async Task HearTheTableTalkOnTheGamePage()
  {
    Api.Game = BeforeHoss;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var page = Render<Game>(p => p.Add(g => g.GameId, Code));
    page.WaitForAssertion(() => page.Find("[data-testid=status]"));

    Api.Game = AfterHoss;
    await page.InvokeAsync(Hub.PushGameChangedAsync);

    page.WaitForAssertion(() => page.Find("[data-testid=reactions] [data-testid=reaction]").GetAttribute("data-spot").Should().Be("left"));
  }

  /// <summary>Text without spaces or word joiners, to compare a bubble's words with the list's.</summary>
  private static string Squeeze(string text) => text.Replace(" ", "").Replace("\u2060", "");
}
