using Hoss.Domain;
using Hoss.Features.ReadyUp;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// What the page shows when things happen at the same time: live pushes whose re-reads finish out of order,
/// and commands that lose a race with another command on the same game (409).
/// </summary>
public sealed class RacesShould : UiTest
{
  private const int Code = 4242;

  private IRenderedComponent<Lobby> Open(int? playerId = null)
  {
    Navigation.NavigateTo(playerId is { } id ? $"/games/{Code}?playerId={id}" : $"/games/{Code}");
    var cut = Render<Lobby>(p => p.Add(l => l.GameId, Code));
    // The page reads the game, joins the live updates, then reads it once more: let both reads finish first.
    cut.WaitForAssertion(() => Api.Requests.Count(r => r.Method == HttpMethod.Get).Should().Be(2));
    cut.WaitForAssertion(() => cut.Find("[data-testid=team-NorthSouth]").TextContent.Should().Contain("Alice"));
    return cut;
  }

  [Fact]
  public void ShowTheNewestViewWhenReReadsFinishInOrder()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    var cut = Open();
    Api.HoldReads();

    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1));
    _ = cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => Api.HeldReads.Should().Be(1));
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1), Player(3, "Carol", 2));
    _ = cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => Api.HeldReads.Should().Be(2));

    Api.ReleaseRead(0);
    cut.WaitForAssertion(() => cut.Find("[data-testid=team-EastWest]").TextContent.Should().Contain("Bob"));
    Api.ReleaseRead(1);

    cut.WaitForAssertion(() => cut.Find("[data-testid=team-NorthSouth]").TextContent.Should().Contain("Carol"));
  }

  [Fact]
  public async Task KeepTheNewerViewWhenAnOlderReReadFinishesLast()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0)) with { Version = 2 };
    var cut = Open();
    Api.HoldReads();

    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1)) with { Version = 3 };
    var older = cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => Api.HeldReads.Should().Be(1));
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1), Player(3, "Carol", 2)) with { Version = 4 };
    var newer = cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => Api.HeldReads.Should().Be(2));

    Api.ReleaseRead(1);
    await newer.WaitAsync(TimeSpan.FromSeconds(5));
    Api.ReleaseRead(0);
    await older.WaitAsync(TimeSpan.FromSeconds(5));

    cut.Find("[data-testid=team-NorthSouth]").TextContent.Should().Contain("Carol");
    Session.Game!.Version.Should().Be(4);
  }

  [Fact]
  public void RetryACommandThatLostARaceWithoutAWord()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Conflict(HttpMethod.Post, Ready);
    Api.Reply(HttpMethod.Post, Ready, new ReadyUpResponse(Code, 1, false));
    var cut = Open(playerId: 1);
    Api.Game = Game(Code, Player(1, "Alice", 0, ready: true));
    // The re-read after the 409 already shows Alice ready; the retried command is still on its way (as on a busy CI
    // runner, where the check below once ran in that gap).
    var retry = Api.HoldBeforeArrival(HttpMethod.Post, Ready, nth: 2);

    cut.Find("[data-testid=ready]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=seat-0] [data-testid=ready-chip]").TextContent.Should().Contain("Ready"));
    retry.SetResult();

    // The chip can turn Ready on the re-read alone: wait for the retried command itself.
    cut.WaitForAssertion(() =>
      Api.Requests.SkipWhile(r => r.Method != HttpMethod.Post).Select(r => (r.Method, r.PathAndQuery)).Take(3).Should().Equal(
        (HttpMethod.Post, Ready), (HttpMethod.Get, $"/api/games/{Code}?playerId=1"), (HttpMethod.Post, Ready)));
    Session.Error.Should().BeNull();
    cut.FindAll("[data-testid=error]").Should().BeEmpty();
  }

  [Fact]
  public void ShowTheUsualErrorWhenTheRetriedCommandIsNoLongerAllowed()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Conflict(HttpMethod.Post, Ready);
    Api.Reject(HttpMethod.Post, Ready, nameof(PlayerAlreadyReady));
    var cut = Open(playerId: 1);

    cut.Find("[data-testid=ready]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain("You're already ready."));
    Api.Requests.Count(r => r.Method == HttpMethod.Post).Should().Be(2);
  }

  [Fact]
  public void AskToTryAgainWhenEveryRetryLosesTheRaceToo()
  {
    Api.Game = Game(Code, Player(1, "Alice", 0));
    Api.Conflict(HttpMethod.Post, Ready, times: 100);
    var cut = Open(playerId: 1);

    cut.Find("[data-testid=ready]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Be(
      "Someone else moved at the same moment. Try again."), TimeSpan.FromSeconds(5));
    Api.Requests.Count(r => r.Method == HttpMethod.Post).Should().Be(6, "the first send and five quiet retries (#95)");
  }

  private static string Ready => $"/api/games/{Code}/players/1/ready";
}
