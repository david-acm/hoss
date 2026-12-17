using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Features;

/// <summary>
/// The bid hint behind the BidHint flag (owner decision 2): on your bid, with Guided on and the flag on, a small chip
/// by YOUR BID says about how many tricks your side takes with its best trump, from the server's advice
/// (docs/decisions/0010-server-sends-results.md), which the page asks for only in Guided mode. Guided off or the flag off:
/// nothing, exactly as before.
/// </summary>
public sealed class BidHintShould : UiTest
{
  private const int Ana = 1;

  private void FlagOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.BidHint] = true });

  private static GameResponse AnasBid() =>
    AnasBidToBeatThree() with { Advice = new Advice(AdviceReason.TooWeak) { Bid = Bid.Pass, Trump = Suit.Hearts, Tricks = 3 } };

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  [Fact]
  public void ShowAboutHowManyTricksYourHandTakesOnYourBid()
  {
    FlagOn();
    Settings.SetGuided(true);

    var cut = Open(AnasBid());

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=bid-hint]")).Should().Be($"≈ 3 tricks if {CardText.Symbol(Suit.Hearts)} is trump"));
    cut.Find("[data-testid=status]").TextContent.Should().Be("YOUR BID");
  }

  [Fact]
  public void AskTheServerForAdviceOnlyInGuidedMode()
  {
    FlagOn();
    var cut = Open(AnasBid());
    Api.Requests.Should().Contain(r => r.PathAndQuery == $"/api/games/{Code}?playerId={Ana}");
    Api.Requests.Should().NotContain(r => r.PathAndQuery.Contains("advice=true"));

    cut.InvokeAsync(() => Settings.SetGuided(true));

    cut.WaitForAssertion(() => Api.Requests.Should().Contain(r => r.PathAndQuery == $"/api/games/{Code}?playerId={Ana}&advice=true"));
    cut.WaitForAssertion(() => cut.FindAll("[data-testid=bid-hint]").Should().HaveCount(1));
  }

  [Fact]
  public void ShowNothingWhileTheFlagIsOff()
  {
    Settings.SetGuided(true);

    var cut = Open(AnasBid());

    cut.FindAll("[data-testid=bid-hint]").Should().BeEmpty();
  }

  [Fact]
  public void ShowNothingWithGuidedOff()
  {
    FlagOn();

    var cut = Open(AnasBid());

    cut.FindAll("[data-testid=bid-hint]").Should().BeEmpty();
  }

  [Fact]
  public void ShowNothingWhileAnotherSeatBids()
  {
    FlagOn();
    Settings.SetGuided(true);

    var cut = Open(AnasBid() with { CurrentSeat = 3, Bids = [new(2, 1, Bid.Two), new(3, 2, Bid.Pass)] });

    cut.FindAll("[data-testid=bid-hint]").Should().BeEmpty();
  }

  [Fact]
  public void AppearWhenTheFlagIsSwitchedOnWithThePageOpen()
  {
    Settings.SetGuided(true);
    var cut = Open(AnasBid());
    cut.FindAll("[data-testid=bid-hint]").Should().BeEmpty();

    cut.InvokeAsync(FlagOn);

    cut.WaitForAssertion(() => cut.FindAll("[data-testid=bid-hint]").Should().HaveCount(1));
  }
}
