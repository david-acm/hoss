using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The game's last trick (issue 467): the card that ends the game lands on the felt, the trick is held a second longer
/// than the others and gathered to its winner, and only then does the game-won screen take the table's place.
/// </summary>
public sealed class LastTrickOfTheGameShould : UiTest
{
  private const int Ana = 1;

  /// <summary>Ana's Hoss (Cy sits out): Ben led Q♠, Dee 9♠, Ana's A♠ takes the sixth trick and the game.</summary>
  private static readonly TrickView GameTrick =
    new(1, [new(1, Card.Parse("QS")), new(3, Card.Parse("9S")), new(0, Card.Parse("AS"))], WonBy: 0);

  private static GameResponse BenAndDeePlayed() =>
    Playing(hand: ["AS"], current: 0, leader: 1, plays: [(1, "QS"), (3, "9S")]);

  private static GameResponse WonOnTheLastTrick() => Won() with { LastTrick = GameTrick };

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={Ana}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  private static int Ms(string? style, string variable) =>
    style is not null && Regex.Match(style, $@"{variable}:\s*(\d+)ms") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;

  [Fact]
  public async Task LandTheLastCardAndGatherTheTrickBeforeTheGameWonScreen()
  {
    var motion = CardMotion.For(HossThemes.Default.Palette);
    var cut = Open(BenAndDeePlayed());

    await PushAsync(cut, WonOnTheLastTrick());

    var collect = cut.WaitForElement("[data-testid=table] [data-testid=trick-collect][data-collect-to=bottom]");
    collect.QuerySelector("[data-arrive-from=bottom] [data-testid=card-AS]").Should().NotBeNull("Ana's last card lands first");
    Ms(collect.GetAttribute("style"), "--collect-delay").Should().Be((int)(motion.Play + motion.Hold + CardMotion.LastTrickLinger).TotalMilliseconds,
      "held a second longer, like any hand's last trick");
    cut.FindAll("[data-testid=game-won]").Should().BeEmpty("the trick goes to Ana first");

    await cut.InvokeAsync(() => Clock.Advance(motion.LastTakenTrick - TimeSpan.FromMilliseconds(1)));
    cut.FindAll("[data-testid=game-won]").Should().BeEmpty();

    await cut.InvokeAsync(() => Clock.Advance(TimeSpan.FromMilliseconds(1)));
    cut.WaitForElement("[data-testid=game-won]");
    cut.FindAll("[data-testid=table]").Should().BeEmpty("the game-won screen has the page");
  }

  /// <summary>The page's layout goes by the stage, and "Finished" is the game-won screen's: the table keeps its own until then.</summary>
  [Fact]
  public async Task KeepTheTablesLayoutWhileTheWinningTrickIsHeld()
  {
    var cut = Open(BenAndDeePlayed());

    await PushAsync(cut, WonOnTheLastTrick());

    cut.WaitForElement("[data-testid=trick-collect]");
    cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("ReadyToDeal", "as after any hand's last trick");

    await cut.InvokeAsync(() => Clock.Advance(CardMotion.For(HossThemes.Default.Palette).LastTakenTrick));
    cut.WaitForElement("[data-testid=game-won]");
    cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be("Finished");
  }

  [Fact]
  public async Task ShowTheGameWonScreenAtOnceWhenTheGameEndedOutOfSight()
  {
    var cut = Open(BenAndDeePlayed());

    await PushAsync(cut, Won());

    cut.WaitForElement("[data-testid=game-won]");
  }

  [Fact]
  public void ShowAFinishedGameAtOnceOnOpening()
  {
    var cut = Open(WonOnTheLastTrick());

    cut.WaitForElement("[data-testid=game-won]");
    cut.FindAll("[data-testid=trick-collect]").Should().BeEmpty();
  }

  [Fact]
  public async Task KeepTheFeltClearOfTheStageChipWhileTheTrickGoes()
  {
    var cut = Open(BenAndDeePlayed());

    await PushAsync(cut, WonOnTheLastTrick());

    cut.WaitForElement("[data-testid=trick-collect]");
    cut.FindAll("[data-testid=stage-placeholder]").Should().BeEmpty();
  }
}
