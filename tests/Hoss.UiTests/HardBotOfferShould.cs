using Hoss.Domain;
using Hoss.Ui;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// HARD is offered only behind one switch, <c>ShowHard</c> on the level sheet and on "Replace with a bot" (off by default:
/// the HardBot feature flag turns it on). Off, the choices are exactly EASY and MEDIUM.
/// </summary>
public sealed class HardBotOfferShould : UiTest
{
  private void RememberedLevel(string stored) =>
    JSInterop.Setup<string?>("localStorage.getItem", BotLevelMemory.StorageKey).SetResult(stored);

  private IRenderedComponent<BotLevelSheet> Sheet(bool? showHard = null, Action<BotLevel>? onPick = null) =>
    Render<BotLevelSheet>(p =>
    {
      p.Add(s => s.Title, "ADD A BOT").Add(s => s.Line, "Sits with US · ready at once.");
      if (showHard is { } show)
        p.Add(s => s.ShowHard, show);
      if (onPick is not null)
        p.Add(s => s.OnPick, onPick);
    });

  private static string[] LevelsOn(IRenderedComponent<BotLevelSheet> cut) =>
    [.. cut.FindAll("[data-testid^=bot-level-]").Select(b => b.GetAttribute("data-testid")!)
      .Where(id => id is not ("bot-level-sheet" or "bot-level-scrim" or "bot-level-close"))];

  [Fact]
  public void Offer_only_easy_and_medium_on_the_sheet_by_default()
  {
    var cut = Sheet();

    cut.WaitForAssertion(() => LevelsOn(cut).Should().Equal("bot-level-Easy", "bot-level-Medium"));
  }

  [Fact]
  public void Offer_hard_last_on_the_sheet_when_shown()
  {
    var cut = Sheet(showHard: true);

    cut.WaitForAssertion(() => LevelsOn(cut).Should().Equal("bot-level-Easy", "bot-level-Medium", "bot-level-Hard"));
    TextOf(cut.Find("[data-testid=bot-level-Hard]")).Should().Contain("HARD").And.Contain("Counts every card · plays to win");
  }

  [Fact]
  public void Pick_hard_and_remember_it()
  {
    BotLevel? picked = null;
    var cut = Sheet(showHard: true, onPick: level => picked = level);

    cut.WaitForElement("[data-testid=bot-level-Hard]").Click();

    picked.Should().Be(BotLevel.Hard);
    JSInterop.Invocations.Should().Contain(i => i.Identifier == "localStorage.setItem"
      && (string?)i.Arguments[0] == BotLevelMemory.StorageKey && (string?)i.Arguments[1] == nameof(BotLevel.Hard));
  }

  [Fact]
  public void Highlight_hard_picked_last_time_while_it_is_shown()
  {
    RememberedLevel("Hard");

    var cut = Sheet(showHard: true);

    cut.WaitForAssertion(() => cut.Find("[data-testid=bot-level-Hard]").GetAttribute("data-highlighted").Should().Be("true"));
    TextOf(cut.Find("[data-testid=bot-level-Hard] [data-testid=last-time]")).Should().Be("LAST TIME");
  }

  [Fact]
  public void Highlight_medium_when_hard_was_picked_last_but_is_not_shown()
  {
    RememberedLevel("Hard");

    var cut = Sheet();

    cut.WaitForAssertion(() => cut.Find("[data-testid=bot-level-Medium]").GetAttribute("data-highlighted").Should().Be("true"));
    cut.FindAll("[data-testid=last-time]").Should().BeEmpty();
  }

  private IRenderedComponent<ReplaceSeat> Replace(bool? showHard = null)
  {
    var cut = Render<ReplaceSeat>(p =>
    {
      p.Add(s => s.Seat, 3).Add(s => s.Name, "Dee");
      if (showHard is { } show)
        p.Add(s => s.ShowHard, show);
    });
    cut.Find("[data-testid=replace-seat-3]").Click();
    return cut;
  }

  [Fact]
  public void Offer_only_easy_and_medium_to_replace_a_seat_by_default() =>
    Replace().FindAll("[data-testid=replace-level]").Select(b => TextOf(b)).Should().Equal("EASY", "MEDIUM");

  [Fact]
  public void Offer_hard_to_replace_a_seat_when_shown() =>
    Replace(showHard: true).FindAll("[data-testid=replace-level]").Select(b => TextOf(b)).Should().Equal("EASY", "MEDIUM", "HARD");
}
