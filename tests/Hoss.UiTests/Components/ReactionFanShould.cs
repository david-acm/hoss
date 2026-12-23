using Hoss.Features.QuickReactions;
using Hoss.Ui.Components;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>The fan of fixed quick reactions over your badge.</summary>
public sealed class ReactionFanShould : UiTest
{
  private IRenderedComponent<ReactionFan> Fan(bool open = true, bool waiting = false, List<string>? picked = null, Action? closed = null) =>
    Render<ReactionFan>(p => p
      .Add(f => f.Open, open)
      .Add(f => f.Waiting, waiting)
      .Add(f => f.OnPick, id => picked?.Add(id))
      .Add(f => f.OnClose, () => closed?.Invoke()));

  [Fact]
  public void ShowEveryReactionAsAMenu()
  {
    var fan = Fan().Find("[data-testid=reaction-fan]");

    fan.GetAttribute("role").Should().Be("menu");
    fan.QuerySelectorAll("button").Select(b => b.GetAttribute("data-testid"))
      .Should().Equal(QuickReactions.All.Select(id => $"quick-{id}"));
  }

  [Fact]
  public void NameEachEmojiInWords()
  {
    var cut = Fan();

    cut.Find("[data-testid=quick-eyes]").GetAttribute("aria-label").Should().Be("Watching!");
    cut.Find("[data-testid=quick-phew]").GetAttribute("aria-label").Should().Be("Phew!");
    cut.Find("[data-testid=quick-party]").GetAttribute("aria-label").Should().Be("Hooray!");
    cut.Find("[data-testid=quick-nice]").GetAttribute("aria-label").Should().Be("Nice!");
  }

  [Fact]
  public void OfferTheClassicTableReactions()
  {
    var cut = Fan();

    cut.Find("[data-testid=quick-jiminy-christmas]").TextContent.Should().Be("Jiminy Christmas!");
    cut.Find("[data-testid=quick-good-night-nurse]").TextContent.Should().Be("Good night nurse!");
    cut.Find("[data-testid=quick-for-petes-sake]").TextContent.Should().Be("For Pete's sake!");
    cut.Find("[data-testid=quick-bless-your-heart]").TextContent.Should().Be("Bless your heart.");
  }

  [Fact]
  public void PickAReaction()
  {
    var picked = new List<string>();
    var cut = Fan(picked: picked);

    cut.Find("[data-testid=quick-your-turn]").Click();

    picked.Should().Equal(QuickReactions.YourTurn);
  }

  [Fact]
  public void WaitWhileYourLastReactionIsFresh() =>
    Fan(waiting: true).FindAll("[data-testid=reaction-fan] button").Should().OnlyContain(b => b.HasAttribute("disabled"));

  [Fact]
  public void CloseOnEscape()
  {
    var closed = false;
    var cut = Fan(closed: () => closed = true);

    cut.Find("[data-testid=reaction-fan]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });

    closed.Should().BeTrue();
  }

  [Fact]
  public void RenderNothingClosed() => Fan(open: false).Markup.Trim().Should().BeEmpty();
}
