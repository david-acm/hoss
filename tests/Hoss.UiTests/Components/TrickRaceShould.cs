using Hoss.Domain;
using Hoss.Ui.Components;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests.Components;

/// <summary>The bar of the hand's six tricks, with the bid as the line both teams race for.</summary>
public sealed class TrickRaceShould : UiTest
{
  private static readonly HandRace WeBidFour = new(Ours: true, Bid.Four, Us: 2, Them: 1);

  private IRenderedComponent<TrickRace> Bar(HandRace race, bool afterTrick = false) =>
    Render<TrickRace>(p => p.Add(r => r.Race, race).Add(r => r.AfterTrick, afterTrick));

  private static string Cells(IRenderedComponent<TrickRace> cut) =>
    string.Concat(cut.FindAll("[data-testid=race-cell]").Select(c => c.GetAttribute("data-side") switch { "us" => "U", "them" => "T", _ => "." }));

  private static string Ticked(IRenderedComponent<TrickRace> cut) =>
    string.Concat(cut.FindAll("[data-testid=race-cell]").Select(c => c.HasAttribute("data-ticked") ? "x" : "."));

  private static string Now(IRenderedComponent<TrickRace> cut) => TextOf(cut.Find("[data-testid=race-words] .now"));

  [Fact]
  public void FillOursFromOneEndAndTheirsFromTheOther()
  {
    Cells(Bar(WeBidFour)).Should().Be("UU...T");
    Cells(Bar(new(Ours: false, Bid.Four, Us: 0, Them: 3))).Should().Be("...TTT");
    Cells(Bar(new(Ours: true, Bid.Hoss, Us: 6, Them: 0))).Should().Be("UUUUUU");
  }

  [Fact]
  public void FlyTheBidOverTheSideThatHasToFill()
  {
    var ours = Bar(WeBidFour);
    ours.Find("[data-testid=trick-race]").ClassList.Should().Contain("ours");
    ours.Find("[data-testid=trick-race]").GetAttribute("style").Should().Contain("--line: 4");
    TextOf(ours.Find("[data-testid=race-flag]")).Should().Be("4");

    var theirs = Bar(new(Ours: false, Bid.DoubleHoss, Us: 0, Them: 0));
    theirs.Find("[data-testid=trick-race]").ClassList.Should().Contain("theirs");
    theirs.Find("[data-testid=trick-race]").GetAttribute("style").Should().Contain("--line: 0");
    TextOf(theirs.Find("[data-testid=race-flag]")).Should().Be("DOUBLE HOSS");
  }

  [Theory]
  [InlineData(2, 1, "WE NEED 2 MORE", "")]
  [InlineData(2, 2, "WE NEED THE LAST 2", "")]
  [InlineData(4, 1, "WE MADE IT!", "made")]
  [InlineData(2, 3, "SET!", "set")]
  public void SayWhereTheRaceStands(int us, int them, string words, string state)
  {
    var cut = Bar(WeBidFour with { Us = us, Them = them });

    Now(cut).Should().Be(words);
    foreach (var name in new[] { "made", "set" })
      cut.Find("[data-testid=trick-race]").ClassList.Contains(name).Should().Be(name == state);
  }

  [Fact]
  public void ReadTheWholeBarOut()
  {
    var bar = Bar(WeBidFour).Find("[data-testid=trick-race]");

    bar.GetAttribute("role").Should().Be("img");
    bar.GetAttribute("aria-label").Should().Be("Tricks this hand: us 2, them 1. WE NEED 2 MORE");
  }

  [Fact]
  public void ShowTheBarAtRestWhenTheTableOpens()
  {
    var cut = Bar(WeBidFour);

    Ticked(cut).Should().Be("......");
    cut.FindAll("[data-testid=race-words] .was").Should().BeEmpty();
  }

  [Fact]
  public void FillTheCellOfTheTrickJustTakenAndHoldTheOldWordsUntilItLands()
  {
    var cut = Bar(WeBidFour);

    cut.Render(p => p.Add(r => r.Race, WeBidFour with { Them = 2 }));

    Cells(cut).Should().Be("UU..TT");
    Ticked(cut).Should().Be("....x.");
    TextOf(cut.Find("[data-testid=race-words] .was")).Should().Be("WE NEED 2 MORE");
    Now(cut).Should().Be("WE NEED THE LAST 2");

    cut.Render(p => p.Add(r => r.Race, WeBidFour with { Us = 3, Them = 2 }));

    Ticked(cut).Should().Be("..x...", "only the newest trick moves");
  }

  /// <summary>The "+1 TRICK" goes to the bar, not to the player who took it (the owner's ask, Dec 26, 2026).</summary>
  [Theory]
  [InlineData(3, 1, "us", 2)]
  [InlineData(2, 2, "them", 4)]
  public void SendThePlusOneToTheCellItFills(int us, int them, string side, int cell)
  {
    var cut = Bar(WeBidFour);
    cut.FindAll("[data-testid=trick-plus]").Should().BeEmpty("no trick was just taken");

    cut.Render(p => p.Add(r => r.Race, WeBidFour with { Us = us, Them = them }));

    var plus = cut.Find("[data-testid=trick-race] [data-testid=trick-plus]");
    TextOf(plus).Should().Be("+1 TRICK");
    plus.GetAttribute("data-side").Should().Be(side);
    plus.GetAttribute("style").Should().Be($"--cell: {cell}");
    plus.GetAttribute("aria-hidden").Should().Be("true", "the bar's label already says the count");
    cut.FindAll("[data-testid=race-cell]")[cell].HasAttribute("data-ticked").Should().BeTrue();
  }

  [Fact]
  public void KeepTheMovingCellWhileTheSameTrickIsDrawnAgain()
  {
    var cut = Bar(WeBidFour);
    cut.Render(p => p.Add(r => r.Race, WeBidFour with { Us = 3 }));

    cut.Render(p => p.Add(r => r.Race, WeBidFour with { Us = 3 }));

    Ticked(cut).Should().Be("..x...", "a re-read of the same table never cuts the motion short");
  }

  [Fact]
  public void WaitLongerForTheHandsLastTrick()
  {
    var cut = Bar(WeBidFour with { Us = 3 });

    cut.Render(p => p.Add(r => r.Race, WeBidFour with { Us = 4 }).Add(r => r.AfterTrick, true));

    cut.Find("[data-testid=trick-race]").ClassList.Should().Contain(["ticking", "after-trick", "made"]);
  }

  [Fact]
  public void StandStillWhenAnotherHandsRaceTakesItsPlace()
  {
    var cut = Bar(WeBidFour);

    cut.Render(p => p.Add(r => r.Race, new HandRace(Ours: false, Bid.Two, Us: 3, Them: 1)));

    Ticked(cut).Should().Be("......");
  }
}
