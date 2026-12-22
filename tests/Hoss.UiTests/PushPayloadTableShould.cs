using Hoss.Features.GetFeatures;
using Hoss.Features.GetGame;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;
using static Hoss.UiTests.Harness.Tables;

namespace Hoss.UiTests;

/// <summary>
/// The table page's answer to a <c>GameChanged</c> push (#405): the hub hands the page the pushed view, and the page
/// applies it when the <c>PushPayload</c> flag is on and it safely can (<see cref="PushPayloadShould"/>), else re-reads as
/// it always did.
/// </summary>
public sealed class PushPayloadTableShould : UiTest
{
  /// <summary>Cy (seat 2) is to play after Ben's Q♠; Ana holds five.</summary>
  private static GameResponse CysTurn() =>
    Playing(hand: ["JH", "JD", "AH", "KS", "10S"], current: 2, leader: 1, plays: [(1, "QS")]) with { Version = 10 };

  /// <summary>Cy played 9♠: Dee's turn, as the server pushes it (no cards, no seat's results).</summary>
  private static GameResponse CyPlayed() =>
    Playing(hand: [], current: 3, leader: 1, plays: [(1, "QS"), (2, "9S")]) with { Version = 11, LegalPlays = [] };

  private int Reads => Api.Requests.Count(r => r.Method == HttpMethod.Get && r.PathAndQuery.StartsWith($"/api/games/{Code}", StringComparison.Ordinal));

  private IRenderedComponent<Game> Open(GameResponse game)
  {
    Api.Game = game;
    Navigation.NavigateTo($"/games/{Code}/play?playerId=1");
    var cut = Render<Game>(p => p.Add(g => g.GameId, Code));
    cut.WaitForAssertion(() => cut.Find("[data-testid=status]"));
    return cut;
  }

  [Fact]
  public async Task Read_the_game_again_on_a_push_with_the_flag_off()
  {
    var cut = Open(CysTurn());
    var reads = Reads;
    Api.Game = CysTurn() with { Version = 11, CurrentSeat = 3 };

    await cut.InvokeAsync(() => Hub.PushGameChangedAsync(CyPlayed()));

    cut.WaitForAssertion(() => Reads.Should().Be(reads + 1));
    HossFeatures.Defaults[HossFeatures.PushPayload].Should().BeFalse("a new flag is off until the owner turns it on");
  }

  [Fact]
  public async Task Show_the_pushed_view_without_reading_with_the_flag_on()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.PushPayload] = true });
    var cut = Open(CysTurn());
    var reads = Reads;

    await cut.InvokeAsync(() => Hub.PushGameChangedAsync(CyPlayed()));

    cut.WaitForAssertion(() => Session.Game!.Version.Should().Be(11));
    Reads.Should().Be(reads, "the pushed view was shown as it came");
    Session.Game!.Hand.Should().HaveCount(5, "Ana keeps her own cards");
  }

  [Fact]
  public async Task Hand_the_pushed_view_to_the_page_and_none_on_a_catch_up()
  {
    var seen = new List<GameResponse?>();
    Hub.GameChanged += pushed =>
    {
      seen.Add(pushed);
      return Task.CompletedTask;
    };

    await Hub.PushGameChangedAsync(CyPlayed());
    await Hub.PushGameChangedAsync();

    seen.Should().HaveCount(2);
    seen[0].Should().NotBeNull();
    seen[0]!.Version.Should().Be(11);
    seen[1].Should().BeNull("a reconnect's catch-up carries no view");
  }
}
