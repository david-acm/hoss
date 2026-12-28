using System.Text.Json;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Features.JoinGame;
using Hoss.Features.PlayWithBots;
using Hoss.Ui;
using Hoss.Ui.Pages;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// What every new table opened from the landing page leaves behind: this device's way back to the seat, how it came in, and
/// whether the table shows who plays with whom first (a table that is dealt at once does; a lobby has its own start).
/// </summary>
public sealed class NewTableShould : UiTest
{
  private const int Code = 555004;

  private IRenderedComponent<Home> Landing()
  {
    Flags.Set(new Dictionary<string, bool> { [HossFeatures.LearnMode] = true });
    var cut = Render<Home>();
    cut.Find("input#name").Input("Alice");
    return cut;
  }

  private static void Tap(IRenderedComponent<Home> cut, string way)
  {
    cut.Find(way switch { "friends" => "[data-testid=play-friends]", "learn" => "[data-testid=learn-to-play]", _ => "[data-testid=play-bots]" }).Click();
    if (way == "bots")
      cut.Find("[data-testid=bot-level-Medium]").Click();
  }

  private void Room()
  {
    var seat = new JoinGameResponse(Code, 1, Team.NorthSouth, 0, "tok");
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(Code));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", seat);
    Api.Reply(HttpMethod.Post, PlayWithBots.Route, seat);
    Api.Game = Game(Code, Player(1, "Alice", 0));
  }

  private IEnumerable<string?> Written(string key) =>
    JSInterop.Invocations["localStorage.setItem"].Where(i => (string?)i.Arguments[0] == key).Select(i => (string?)i.Arguments[1]);

  [Theory]
  [InlineData("friends", "friends", false)]
  [InlineData("bots", "bots", true)]
  [InlineData("learn", "bots", true)]
  public void RememberTheSeatAndTheWayIn(string way, string wayIn, bool dealtAtOnce)
  {
    Room();
    var cut = Landing();

    Tap(cut, way);

    cut.WaitForAssertion(() => Navigation.Uri.Should().Contain($"/games/{Code}"));
    Written(SeatMemory.StorageKey).Should().ContainSingle()
      .Which.Should().Be(JsonSerializer.Serialize(new RememberedSeat(Code, 1, "Alice", "tok"), JsonSerializerOptions.Web));
    Written(PlayerMemory.WayInKey).Should().Equal(wayIn);
    Written(PlayerMemory.NameKey).Should().Equal("Alice");
    Session.ConsumeJustStarted(Code).Should().Be(dealtAtOnce);
  }

  [Theory]
  [InlineData("friends")]
  [InlineData("bots")]
  [InlineData("learn")]
  public void RememberNothingWhenTheServerOpensNone(string way)
  {
    Api.Reject(HttpMethod.Post, way == "friends" ? "/api/games" : PlayWithBots.Route, ProblemTitles.TablesFull);
    var cut = Landing();

    Tap(cut, way);

    cut.WaitForElement("[data-testid=tables-full]");
    Written(SeatMemory.StorageKey).Should().BeEmpty();
    Written(PlayerMemory.WayInKey).Should().BeEmpty();
    Settings.Guided.Should().BeFalse("only an opened lesson turns it on");
  }
}
