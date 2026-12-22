using System.Text.Json;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.CreateGame;
using Hoss.Features.GetFeatures;
using Hoss.Features.JoinGame;
using Hoss.Features.PlayWithBots;
using Hoss.Ui.Pages;
using Hoss.Ui.Text;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// The landing page when the server turns a new table away (docs/table-limits.md): a friendly card over the page says so and
/// offers to try again, for PLAY WITH FRIENDS, PLAY WITH BOTS and LEARN TO PLAY. TRY AGAIN repeats what was tapped (the
/// level included); the name stays, and every way in works again.
/// </summary>
public sealed class TablesFullShould : UiTest
{
  private const int Code = 555003;

  private IRenderedComponent<Home> Landing(Words? words = null)
  {
    Flags.Set(new Dictionary<string, bool>(HossFeatures.Defaults) { [HossFeatures.LearnMode] = true });
    var cut = words is null ? Render<Home>() : Render<Home>(p => p.AddCascadingValue(words));
    cut.Find("input#name").Input("Alice");
    return cut;
  }

  private static string RouteOf(string way) => way == "friends" ? "/api/games" : PlayWithBots.Route;

  private void Full(string way) =>
    Api.Reject(HttpMethod.Post, RouteOf(way), ProblemTitles.TablesFull, "The server's own sentence.");

  private void BotsFull(string way) =>
    Api.Reject(HttpMethod.Post, RouteOf(way), ProblemTitles.BotTablesFull, "The server's own sentence.");

  private void RoomAgain()
  {
    var seat = new JoinGameResponse(Code, 1, Team.NorthSouth, 0, "tok");
    Api.Reply(HttpMethod.Post, "/api/games", new CreateGameResponse(Code));
    Api.Reply(HttpMethod.Post, $"/api/games/{Code}/players", seat);
    Api.Reply(HttpMethod.Post, PlayWithBots.Route, seat);
    Api.Game = Game(Code, Player(1, "Alice", 0));
  }

  private static void Tap(IRenderedComponent<Home> cut, string way)
  {
    cut.Find(way switch { "friends" => "[data-testid=play-friends]", "learn" => "[data-testid=learn-to-play]", _ => "[data-testid=play-bots]" }).Click();
    if (way == "bots")
      cut.Find("[data-testid=bot-level-Medium]").Click();
  }

  private List<(string Path, string? Body)> Starts() =>
    [.. Api.Requests.Where(r => r.Method == HttpMethod.Post && r.PathAndQuery != "/api/usage").Select(r => (r.PathAndQuery, r.Body))];

  [Theory]
  [InlineData("friends")]
  [InlineData("bots")]
  [InlineData("learn")]
  public void Say_so_kindly_and_keep_every_way_in_and_the_name(string way)
  {
    Full(way);
    var cut = Landing();

    Tap(cut, way);

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=tables-full-title]")).Should().Be("All tables are full"));
    TextOf(cut.Find("[data-testid=tables-full-line]")).Should().Be("Please try again in a few minutes. You can still join a friend's table with a code.");
    cut.FindAll("[data-testid=error]").Should().BeEmpty("the card says it once");
    cut.Find("[data-testid=tables-full-ok]").Click();
    cut.FindAll("[data-testid=tables-full]").Should().BeEmpty();
    cut.Find("input#name").GetAttribute("value").Should().Be("Alice");
    foreach (var control in new[] { "play-friends", "play-bots", "learn-to-play" })
      cut.Find($"[data-testid={control}]").HasAttribute("disabled").Should().BeFalse();
    Starts().Should().ContainSingle("nothing is sent again by itself");
    Navigation.Uri.Should().Be("http://localhost/");
  }

  [Theory]
  [InlineData("friends", "http://localhost/games/555003?playerId=1")]
  [InlineData("bots", "http://localhost/games/555003/play?playerId=1")]
  [InlineData("learn", "http://localhost/games/555003/play?playerId=1&learn=true")]
  public void Try_the_same_start_again_on_a_tap(string way, string table)
  {
    Full(way);
    var cut = Landing();
    Tap(cut, way);
    cut.WaitForElement("[data-testid=tables-full]");
    RoomAgain();

    cut.Find("[data-testid=tables-full-retry]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be(table));
    Starts()[1].Should().Be(Starts()[0], "the same table, the level and the name included");
  }

  [Theory]
  [InlineData("bots")]
  [InlineData("learn")]
  public void Say_that_only_bot_tables_are_full_while_friends_still_get_in(string way)
  {
    BotsFull(way);
    var cut = Landing();

    Tap(cut, way);

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=tables-full-title]")).Should().Be("Bot tables are full"));
    TextOf(cut.Find("[data-testid=tables-full-line]")).Should().Be("You can still play with friends, or try again in a few minutes.");
    TextOf(cut.Find("[data-testid=tables-full-friends]")).Should().Be("PLAY WITH FRIENDS");
    cut.FindAll("[data-testid=error]").Should().BeEmpty("the card says it once");
    cut.Find("[data-testid=tables-full-ok]").Click();
    cut.FindAll("[data-testid=tables-full]").Should().BeEmpty();
    cut.FindAll("[data-testid=error]").Should().BeEmpty();
    cut.Find("input#name").GetAttribute("value").Should().Be("Alice");
    Starts().Should().ContainSingle("nothing is sent again by itself");
  }

  [Fact]
  public void Say_that_only_bot_tables_are_full_in_Spanish()
  {
    BotsFull("bots");
    var cut = Landing(Words.Spanish);

    Tap(cut, "bots");

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=tables-full-title]")).Should().Be("Las mesas con bots están llenas"));
    TextOf(cut.Find("[data-testid=tables-full-line]")).Should().Be("Puedes jugar con amigos o volver a intentarlo en unos minutos.");
    TextOf(cut.Find("[data-testid=tables-full-friends]")).Should().Be("JUGAR CON AMIGOS");
  }

  [Theory]
  [InlineData("bots")]
  [InlineData("learn")]
  public void Open_a_table_with_friends_from_the_card(string way)
  {
    BotsFull(way);
    var cut = Landing();
    Tap(cut, way);
    cut.WaitForElement("[data-testid=tables-full-friends]");
    RoomAgain();

    cut.Find("[data-testid=tables-full-friends]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be("http://localhost/games/555003?playerId=1"));
  }

  [Fact]
  public void Say_all_are_full_when_the_friends_table_from_the_card_is_turned_away_too()
  {
    BotsFull("bots");
    Full("friends");
    var cut = Landing();
    Tap(cut, "bots");
    cut.WaitForElement("[data-testid=tables-full-friends]");

    cut.Find("[data-testid=tables-full-friends]").Click();

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=tables-full-title]")).Should().Be("All tables are full"));
    cut.FindAll("[data-testid=tables-full-friends]").Should().BeEmpty("friends are turned away too");
  }

  [Fact]
  public void Try_the_same_bot_table_again_from_the_bots_card()
  {
    BotsFull("bots");
    var cut = Landing();
    Tap(cut, "bots");
    cut.WaitForElement("[data-testid=tables-full]");
    RoomAgain();

    cut.Find("[data-testid=tables-full-retry]").Click();

    cut.WaitForAssertion(() => Navigation.Uri.Should().Be("http://localhost/games/555003/play?playerId=1"));
    Starts()[1].Should().Be(Starts()[0]);
  }

  [Fact]
  public void Offer_it_again_while_the_tables_stay_full()
  {
    Full("bots");
    var cut = Landing();
    Tap(cut, "bots");
    cut.WaitForElement("[data-testid=tables-full]");

    cut.Find("[data-testid=tables-full-retry]").Click();

    cut.WaitForAssertion(() => Starts().Should().HaveCount(2));
    cut.WaitForElement("[data-testid=tables-full]");
  }

  [Fact]
  public void Show_another_failure_of_the_second_try_as_before()
  {
    Full("bots");
    var cut = Landing();
    Tap(cut, "bots");
    cut.WaitForElement("[data-testid=tables-full]");
    Api.Unreachable(HttpMethod.Post, PlayWithBots.Route);

    cut.Find("[data-testid=tables-full-retry]").Click();

    cut.WaitForAssertion(() => cut.Find("[data-testid=error]").TextContent.Should().Contain(Hoss.Ui.GameSession.Unreachable));
    cut.FindAll("[data-testid=tables-full]").Should().BeEmpty();
  }

  [Fact]
  public void Say_it_in_Spanish()
  {
    Full("friends");
    var cut = Landing(Words.Spanish);

    Tap(cut, "friends");

    cut.WaitForAssertion(() => TextOf(cut.Find("[data-testid=tables-full-title]")).Should().Be("Todas las mesas están llenas"));
    TextOf(cut.Find("[data-testid=tables-full-line]")).Should().Be("Vuelve a intentarlo en unos minutos. Con un código todavía puedes unirte a una mesa.");
    TextOf(cut.Find("[data-testid=tables-full-retry]")).Should().Be("REINTENTAR");
  }

  /// <summary>What the page kept from the tap survives in the request: TRY AGAIN after a pick of Medium asks for Medium.</summary>
  [Fact]
  public void Not_ask_for_the_level_again()
  {
    Full("bots");
    var cut = Landing();
    Tap(cut, "bots");
    cut.WaitForElement("[data-testid=tables-full]");

    cut.Find("[data-testid=tables-full-retry]").Click();

    cut.WaitForAssertion(() => Starts().Should().HaveCount(2));
    using var body = JsonDocument.Parse(Starts()[1].Body!);
    body.RootElement.GetProperty("level").GetString().Should().Be("Medium");
  }
}
