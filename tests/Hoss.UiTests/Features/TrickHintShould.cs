using Hoss.Domain;
using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests.Features;

/// <summary>
/// Guided mode's reason for the trick just taken, behind the TrickHint flag: the line above the hand says why its card won
/// ("9♥ won: trump beats ♠") until the next trick has something to say there, and the last trick's review keeps it. Guided off or the flag
/// off: nothing, exactly as before. Who won is the server's word (docs/decisions/0010-server-sends-results.md).
/// </summary>
public sealed class TrickHintShould : UiTest
{
  private const int Ana = 1;

  private static readonly string Why = $"9{CardText.Symbol(Suit.Hearts)} won: trump beats {CardText.Symbol(Suit.Spades)}";

  private void FlagOn() => Flags.Set(new Dictionary<string, bool> { [HossFeatures.TrickHint] = true });

  /// <summary>Hearts are trump: Ben led A♠ and Cy's 9♥ took it; now the cards of the next trick.</summary>
  private static GameResponse AfterCysNine(int current = 2, int leader = 2, params (int Seat, string Card)[] plays) =>
    Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: current, leader: leader, plays: plays) with
    {
      LastTrick = new TrickView(1, [new(1, Card.Parse("AS")), new(2, Card.Parse("9H")), new(3, Card.Parse("QS")), new(0, Card.Parse("9S"))], WonBy: 2),
    };

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  private static string? DetailOf(IRenderedComponent<Game> cut) =>
    cut.FindAll("[data-testid=status-detail]").Select(TextOf).SingleOrDefault();

  [Fact]
  public void SayWhyTheTrickWasWonInGuidedMode()
  {
    FlagOn();
    Settings.SetGuided(true);

    var cut = Open(AfterCysNine());

    cut.WaitForAssertion(() => DetailOf(cut).Should().Be(Why));
  }

  [Theory]
  [InlineData(true, false)]
  [InlineData(false, true)]
  public void SayNothingWithTheFlagOrGuidedOff(bool flag, bool guided)
  {
    if (flag)
      FlagOn();
    Settings.SetGuided(guided);

    var cut = Open(AfterCysNine());

    DetailOf(cut).Should().BeNull();
    cut.FindAll("[data-testid=panel-why], [data-testid=sheet-why]").Should().BeEmpty();
  }

  [Fact]
  public void GiveWayToTheNextTricksOwnWords()
  {
    FlagOn();
    Settings.SetGuided(true);

    var cut = Open(AfterCysNine(current: 0, leader: 2, (2, "9C"), (3, "AC")));

    cut.WaitForAssertion(() => DetailOf(cut).Should().NotBeNull().And.NotBe(Why));
  }

  [Fact]
  public void KeepItUnderTheLastTricksCards()
  {
    FlagOn();
    Settings.SetGuided(true);

    var cut = Open(AfterCysNine(current: 0, leader: 2, (2, "9C"), (3, "AC")));

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=panel-why]")).Should().Be(Why));
    cut.Find("[data-testid=game-info]").Click();
    TextOf(cut.Find("[data-testid=sheet-why]")).Should().Be(Why);
  }

  [Fact]
  public void SayNothingBeforeTheFirstTrickIsTaken()
  {
    FlagOn();
    Settings.SetGuided(true);

    var cut = Open(AfterCysNine() with { LastTrick = null });

    DetailOf(cut).Should().BeNull();
  }

  [Fact]
  public void ComeAndGoWithTheSetting()
  {
    FlagOn();
    var cut = Open(AfterCysNine());
    DetailOf(cut).Should().BeNull();

    cut.InvokeAsync(() => Settings.SetGuided(true));

    cut.WaitForAssertion(() => DetailOf(cut).Should().Be(Why));
  }
}
