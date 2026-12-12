using Hoss.Domain;
using Hoss.Ui.Components;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>The small table parts: seat badges, score bar, tricks line, pills, trick area, status line.</summary>
public sealed class TableComponentsShould : UiTest
{
  [Fact]
  public void RingTheSeatWhoseTurnItIs()
  {
    var cut = Render<SeatBadge>(p => p.Add(s => s.Seat, 1).Add(s => s.Name, "Ben").Add(s => s.Turn, true));

    var badge = cut.Find("[data-testid=seat-badge-1]");
    badge.ClassList.Should().Contain("turn");
    badge.GetAttribute("aria-label").Should().Be("Ben, other team, their turn");
    cut.Find(".team-marker").ClassList.Should().Contain("them");
  }

  [Fact]
  public void DimAndTagASeatThatSitsOut()
  {
    var cut = Render<SeatBadge>(p => p.Add(s => s.Seat, 2).Add(s => s.Name, "Cy").Add(s => s.Us, true).Add(s => s.Out, true));

    cut.Find("[data-testid=seat-badge-2]").ClassList.Should().Contain("out");
    cut.Find(".out-tag").TextContent.Should().Be("OUT");
    cut.Find(".team-marker").ClassList.Should().Contain("us");
  }

  [Fact]
  public void ShowTheGameScoreUsFirst()
  {
    var cut = Render<ScoreBar>(p => p.Add(s => s.Us, 18).Add(s => s.Them, 24));

    cut.Find("[data-testid=game-score]").TextContent.Should().Contain("GAME SCORE · FIRST TO 31");
    cut.Find("[data-testid=game-score]").GetAttribute("aria-label").Should().Be("Game score: us 18, them 24, first to 31");
    (cut.Find("[data-testid=score-us]").TextContent, cut.Find("[data-testid=score-them]").TextContent).Should().Be(("18", "24"));
  }

  [Fact]
  public void OpenAndCloseTheGameInfoFromTheRoundButton()
  {
    var toggled = 0;
    var cut = Render<ScoreBar>(p => p.Add(s => s.OnToggle, () => toggled++));

    var button = cut.Find("[data-testid=game-info]");
    (button.GetAttribute("aria-label"), button.GetAttribute("aria-expanded")).Should().Be(("Game info", "false"));
    button.Click();
    toggled.Should().Be(1);

    cut.Render(p => p.Add(s => s.SheetOpen, true));
    button = cut.Find("[data-testid=game-info]");
    (button.GetAttribute("aria-label"), button.GetAttribute("aria-expanded")).Should().Be(("Close game info", "true"));
    button.ClassList.Should().Contain("open");
  }

  [Fact]
  public void CountTricksUsFirstWithWhatTheBiddersNeed()
  {
    var cut = Render<TricksLine>(p => p.Add(t => t.Us, 0).Add(t => t.Them, 1).Add(t => t.Need, "NEED 4"));

    TextOf(cut.Find("[data-testid=tricks-line]")).Replace(" ", "").Should().Be("TRICKSUS0·THEM1·NEED4");
    cut.Find("[data-testid=tricks-line]").GetAttribute("aria-label").Should().Be("Tricks this hand: us 0, them 1. NEED 4");
  }

  [Fact]
  public void ShowTrumpAndTheSuitAsked()
  {
    var cut = Render<TablePills>(p => p.Add(t => t.Trump, Suit.Hearts).Add(t => t.Asked, Suit.Spades));

    TextOf(cut.Find("[data-testid=trump-pill]")).Should().Be("Hearts is trump");
    TextOf(cut.Find("[data-testid=asked-pill]")).Should().Be("Spades were asked");
  }

  [Fact]
  public void SayNoSuitWasAskedBeforeTheFirstCard()
  {
    var cut = Render<TablePills>(p => p.Add(t => t.Trump, Suit.Hearts));

    TextOf(cut.Find("[data-testid=asked-pill]")).Should().Be("No suit asked yet");
  }

  [Fact]
  public void LayEachCardOnThePlayersSide()
  {
    var cut = Render<TrickArea>(p => p.Add(t => t.Trump, Suit.Hearts).Add(t => t.Slots, new TrickSlot[]
    {
      new(SeatPosition.Left, 1, "BEN · LED", Card.Parse("QS")),
      new(SeatPosition.Right, 3, "DEE", Card.Parse("AS"), Tag: "HIGH"),
      new(SeatPosition.Bottom, 0, "YOU", Card: null, Placeholder: true),
    }));

    cut.Find("[data-testid=trick-left]").TextContent.Should().Contain("BEN · LED");
    cut.Find("[data-testid=trick-left] [data-testid=card-QS]").Should().NotBeNull();
    cut.Find("[data-testid=trick-right] [data-testid=card-tag]").TextContent.Should().Be("HIGH");
    cut.Find("[data-testid=trick-right] [data-testid=card-AS]").ClassList.Should().Contain("winning");
    cut.Find("[data-testid=trick-bottom]").TextContent.Should().Contain("YOURCARD");
    cut.FindAll("[data-testid=trick-top]").Should().BeEmpty();
  }

  [Fact]
  public void AnnounceTheStatusPolitely()
  {
    var cut = Render<StatusLine>(p => p.Add(s => s.Name, "Ana").Add(s => s.Turn, true).Add(s => s.Text, "YOUR TURN · FOLLOW ♠"));

    var status = cut.Find("[data-testid=status]");
    (status.GetAttribute("role"), status.GetAttribute("aria-live"), status.TextContent).Should().Be(("status", "polite", "YOUR TURN · FOLLOW ♠"));
    cut.Find("[data-testid=my-badge]").ClassList.Should().Contain("turn");
  }

  [Fact]
  public void ShowARejectionAsAnError()
  {
    var cut = Render<StatusLine>(p => p.Add(s => s.Text, "It's not your turn.").Add(s => s.Error, true));

    cut.Find("[data-testid=status]").ClassList.Should().Contain("error");
    cut.FindAll("[data-testid=my-badge]").Should().BeEmpty("a spectator has no badge");
  }
}
