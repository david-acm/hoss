using System.Net;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.Rematch;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>The game-won screen: the hand-by-hand history and the one-tap rematch.</summary>
public sealed class GameWonShould : UiTest
{
  private const int Ana = 1, Ben = 2, Rematch = 5150;

  private IRenderedComponent<Game> Open(GameResponse game, int? playerId = Ana)
  {
    Api.Game = game;
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}/play?playerId={id}" : $"/games/{Code}/play");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=game-won]").Should().NotBeNull());
    return cut;
  }

  private static IReadOnlyList<string> Rows(IRenderedComponent<Game> cut) =>
    [.. cut.FindAll("[data-testid=hand-history] tbody tr").Select(TextOf)];

  [Fact]
  public void ListTheMostRecentHandsFromOurSideAfterOneRowForTheEarlierOnes()
  {
    var cut = Open(Won());

    var table = cut.Find("[data-testid=hand-history]");
    TextOf(table.QuerySelector("thead")!).Should().Be("HAND CONTRACT +/− US THEM");
    Rows(cut).Should().Equal(
      "1–4 4 earlier hands",
      "5 Our Hoss, 6 of 6 Ana +12 13 8",
      "6 Their Hoss, 6 of 6 Ben +12 13 20",
      "7 We bid 5, took 5 Cy +5 18 20",
      "8 They bid 4, took 4 Dee +4 18 24",
      "9 We bid 4, took 5 Ana +5 23 24",
      "10 Our Hoss, 6 of 6 Ana +12 35 24");
  }

  [Fact]
  public void ShowTheSameHandsAsTheirsToTheOtherTeam()
  {
    var cut = Open(Won(), Ben);

    Rows(cut).Last().Should().Be("10 Their Hoss, 6 of 6 Ana +12 24 35");
    cut.FindAll("[data-testid=history-row]").Last().ClassList.Should().Contain("them");
  }

  // Owner decision 12: a set Hoss stops at the first lost trick, so its row says what the lone player took, not "of 6".
  [Fact]
  public void SayHowManyTricksASetHossTook()
  {
    var cut = Open(Won() with { History = [Hand(1, bidder: 0, Bid.Hoss, tricks: 1, points: -12, -12, 0), Hand(2, bidder: 1, Bid.DoubleHoss, tricks: 0, points: -24, -12, -24)] });

    Rows(cut).Should().Equal(
      "1 Our Hoss, took 1 Ana −12 -12 0",
      "2 Their Double Hoss, took 0 Ben −24 -12 -24");
  }

  [Fact]
  public void MarkASetHandAsALoss()
  {
    var cut = Open(Won() with { History = [.. NorthSouthWinHistory.Take(3)] });

    Rows(cut).Should().Equal(
      "1 We bid 2, took 4 Cy +4 4 0",
      "2 They bid 3, took 4 Ben +4 4 4",
      "3 We bid 3, took 2 Ana −3 1 4");
    cut.FindAll("[data-testid=history-points]")[2].ClassList.Should().Contain("set");
    cut.FindAll("[data-testid=history-earlier]").Should().BeEmpty();
  }

  [Fact]
  public void StartTheRematchAndGoToItsLobby()
  {
    var cut = Open(Won());
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/rematch", new RematchResponse(Code, Rematch));

    var button = cut.Find("[data-testid=play-again]");
    button.TextContent.Trim().Should().Be("PLAY AGAIN");
    button.Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Rematch}?playerId={Ana}"));
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post && r.PathAndQuery == "/api/games", "the old new-lobby behaviour is gone");
  }

  [Fact]
  public void OfferToJoinTheRematchSomeoneElseStartedLive()
  {
    var cut = Open(Won());
    Api.Game = Won() with { RematchGameId = Rematch };

    cut.InvokeAsync(Hub.PushGameChangedAsync);

    cut.WaitForAssertion(() => cut.Find("[data-testid=play-again]").TextContent.Trim().Should().Be("JOIN REMATCH"));
    cut.Find("[data-testid=play-again]").Click();
    Navigation.Uri.Should().EndWith($"/games/{Rematch}?playerId={Ana}");
    Api.Requests.Should().NotContain(r => r.Method == HttpMethod.Post);
  }

  [Fact]
  public void FollowTheRematchWhenAnotherPressWonTheRace()
  {
    var cut = Open(Won());
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players/{Ana}/rematch", HttpStatusCode.Conflict);
    Api.Game = Won() with { RematchGameId = Rematch };

    cut.Find("[data-testid=play-again]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().EndWith($"/games/{Rematch}?playerId={Ana}"));
    Session.Error.Should().BeNull();
  }

  [Fact]
  public void NotLetASpectatorStartARematch()
  {
    var cut = Open(Won(), playerId: null);

    cut.Find("[data-testid=play-again]").HasAttribute("disabled").Should().BeTrue();
  }

  [Fact]
  public void HideSupportAfterTheGameWhenTipJarIsOff()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = false });

    var cut = Open(Won());

    cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
  }

  [Fact]
  public void OfferSupportAfterTheGameWhenTipJarIsOn()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });

    var cut = Open(Won());

    cut.FindAll("[data-testid=support-hoss]").Should().ContainSingle();
  }

  [Fact]
  public void NeverOfferSupportAfterALoss()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });

    var cut = Open(Won(), Ben);

    cut.FindAll("[data-testid=support-hoss]").Should().BeEmpty();
  }

  [Fact]
  public void OpenAndCloseTheSupportSheetFromTheGameWonScreen()
  {
    Flags.Set(new Dictionary<string, bool> { ["TipJar"] = true });
    Api.Reply(HttpMethod.Post, "/api/usage", HttpStatusCode.NoContent);
    var cut = Open(Won());

    cut.Find("[data-testid=support-hoss]").Click();
    cut.Find("[data-testid=support-sheet]").Should().NotBeNull();

    cut.Find("[data-testid=close-support]").Click();
    cut.FindAll("[data-testid=support-sheet]").Should().BeEmpty();
    cut.Find("[data-testid=game-won]").Should().NotBeNull();
  }
}
