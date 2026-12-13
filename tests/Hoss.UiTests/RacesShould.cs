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
    Api.Game = Game(Code, Player(1, "Alice", 0), Player(2, "Bob", 1), Player(3, "Carol", 2));
    _ = cut.InvokeAsync(Hub.PushGameChangedAsync);
    cut.WaitForAssertion(() => Api.HeldReads.Should().Be(2));

    Api.ReleaseRead(0);
    cut.WaitForAssertion(() => cut.Find("[data-testid=team-EastWest]").TextContent.Should().Contain("Bob"));
    Api.ReleaseRead(1);

    cut.WaitForAssertion(() => cut.Find("[data-testid=team-NorthSouth]").TextContent.Should().Contain("Carol"));
  }
}
