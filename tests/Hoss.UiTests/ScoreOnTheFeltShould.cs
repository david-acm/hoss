using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.BiddingTables;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The score along the felt's foot at every stage: each team's total at its end, the leader's rim lit, and between them the
/// hand's race for the bid once there is one.
/// </summary>
public sealed class ScoreOnTheFeltShould : UiTest
{
  private IRenderedComponent<Game> Open(GameResponse game, int playerId = 1)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId={playerId}");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game]").GetAttribute("data-stage").Should().Be(game.Stage.ToString()));
    return cut;
  }

  private async Task PushAsync(IRenderedComponent<Game> cut, GameResponse next)
  {
    Api.Game = next;
    await cut.InvokeAsync(Hub.PushGameChangedAsync);
  }

  [Fact]
  public void PutEachTeamsTotalAtItsEnd()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.FindAll("[data-testid=table] [data-testid=game-score] > *").Select(e => TextOf(e).Replace(" ", "")).Should().Equal("US18", "THEM24");
    cut.Find("[data-testid=game-score]").GetAttribute("aria-label").Should().Be("Game score: us 18, them 24, first to 31");
  }

  [Theory]
  [InlineData(1, "them")]
  [InlineData(2, "us")]
  public void LightTheRimOfTheTeamAhead(int viewer, string ahead)
  {
    var cut = Open(AnasTurnToFollowSpades(), viewer);

    foreach (var side in new[] { "us", "them" })
      cut.Find($"[data-testid=total-{side}]").ClassList.Contains("leads").Should().Be(side == ahead);
  }

  [Fact]
  public void LightNeitherRimOnATie()
  {
    var cut = Open(AnasTurnToFollowSpades() with { Scores = new ScoresView(-4, -4) });

    cut.FindAll(".leads").Should().BeEmpty();
    TextOf(cut.Find("[data-testid=score-us]")).Should().Be("-4");
  }

  [Fact]
  public void ShowTheTotalsWithoutARaceWhileBidsGoRound()
  {
    var cut = Open(AnasBidToBeatThree());

    cut.Find("[data-testid=table] [data-testid=game-score]").Should().NotBeNull();
    cut.FindAll("[data-testid=trick-race]").Should().BeEmpty("there is no bid to reach yet");
  }

  [Fact]
  public void RaceForTheBidInPlaceOfTheTricksLine()
  {
    var cut = Open(AnasTurnToFollowSpades());

    cut.Find("[data-testid=table] [data-testid=trick-race]").GetAttribute("aria-label").Should().Be("Tricks this hand: us 0, them 1. WE NEED 4 MORE");
    cut.FindAll("[data-testid=table] [data-testid=tricks-line]").Should().BeEmpty();
  }

  /// <summary>The trick that sets the bid crosses the line in front of the players, as it is gathered, before the summary opens.</summary>
  [Fact]
  public async Task CrossTheLineWithTheHandsLastTrick()
  {
    var before = AnasTurnToFollowSpades() with { TricksTaken = new TricksView(NorthSouth: 2, EastWest: 2) };
    var cut = Open(before);

    await PushAsync(cut, Scored(taken: 2, points: -4, northSouth: 14, played: 5) with { LastTrick = before.LastTrick });

    var race = cut.WaitForElement("[data-testid=table] [data-testid=trick-race].set");
    race.ClassList.Should().Contain(["ticking", "after-trick"]);
    TextOf(race.QuerySelector("[data-testid=race-words] .was")!).Should().Be("WE NEED THE LAST 2");
    TextOf(race.QuerySelector("[data-testid=race-words] .now")!).Should().Be("SET!");
  }

  /// <summary>The rims turn with the total that moved the lead, not before the last trick is in.</summary>
  [Theory]
  [InlineData(30, "won", "lost")]
  [InlineData(24, null, "lost")]
  [InlineData(22, null, null)]
  public async Task TurnTheRimsOnlyWhenTheLeadMoves(int ours, string? us, string? them)
  {
    var cut = Open(AnasTurnToFollowSpades());

    await PushAsync(cut, Scored(taken: 4, points: ours - 18, northSouth: ours, played: 6));

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=score-us] .final")).Should().Be($"{ours}"));
    cut.Find("[data-testid=total-us]").GetAttribute("data-lead").Should().Be(us);
    cut.Find("[data-testid=total-them]").GetAttribute("data-lead").Should().Be(them);
  }

  [Fact]
  public void SayOnlyWhatWinsTheGameInTheTopBar()
  {
    var cut = Open(AnasTurnToFollowSpades());

    TextOf(cut.Find(".top [data-testid=first-to]")).Should().Be("FIRST TO 31");
    cut.FindAll(".top [data-testid=score-us]").Should().BeEmpty("the score is on the felt");
  }

  [Fact]
  public void FillInSpanish()
  {
    Api.Game = AnasTurnToFollowSpades();
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code).AddCascadingValue(Words.Spanish));

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=race-words]")).Should().Be("NOS FALTAN 4"));
    TextOf(cut.Find("[data-testid=total-us] .who")).Should().Be("NOS");
    TextOf(cut.Find("[data-testid=total-them] .who")).Should().Be("ELLOS");
    TextOf(cut.Find("[data-testid=first-to]")).Should().Be("GANA QUIEN LLEGUE A 31");
  }
}
