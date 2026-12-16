namespace Hoss.WebTests.AppApi;

/// <summary>
/// The check itself, on fixtures (no host): which changes to the server break a request the released app sends, and
/// what the switch does with a break.
/// </summary>
public class AppApiCompatibilityShould
{
  private const string Seat = "X-Hoss-Seat";

  private static readonly AppRequest AddBot = new(["AddBotAsync"], "POST", "/api/games/{gameId}/players/{playerId}/bots", [], [Seat],
    new Dictionary<string, string> { ["team"] = "enum(NorthSouth|EastWest)", ["level"] = "enum(Easy|Medium)" });

  private static readonly AppRequest GetGame = new(["RefreshAsync"], "GET", "/api/games/{gameId}", ["playerId"], [Seat], null);

  private static readonly AppApiContract App = new("TestFlight build 6", [AddBot, GetGame],
    new AppHub("/hubs/game", [new HubCall("JoinGame", ["integer"])]));

  private static ServerRoute AddBotRoute(
    string route = "/api/games/{gameId:int}/players/{playerId:int}/bots",
    IReadOnlyDictionary<string, string>? body = null,
    IReadOnlySet<string>? required = null,
    IReadOnlyList<ServerParam>? headers = null) =>
    new("POST", route, [], headers ?? [new ServerParam(Seat, Required: true)],
      body ?? new Dictionary<string, string> { ["team"] = "enum(NorthSouth|EastWest)", ["level"] = "enum(Easy|Medium|Hard)" },
      required ?? new HashSet<string> { "team", "level" });

  private static readonly ServerRoute GetGameRoute =
    new("GET", "/api/games/{gameId:int}", [new ServerParam("playerId", Required: false)], [new ServerParam(Seat, Required: false)], null, new HashSet<string>());

  private static readonly ServerHub Hub = new("/hubs/game", [new HubCall("JoinGame", ["integer"])]);

  private static ServerApi Server(params ServerRoute[] routes) => new(routes, [Hub]);

  [Fact]
  public void Find_nothing_broken_when_the_server_serves_every_request_as_before()
  {
    AppApiCompatibility.Check(App, Server(AddBotRoute(), GetGameRoute)).Should().BeEmpty();
  }

  [Fact]
  public void Report_a_removed_route()
  {
    AppApiCompatibility.Check(App, Server(GetGameRoute)).Should().ContainSingle()
      .Which.Should().Be(new AppApiBreak(AddBot.ToString(),
        "no route matches POST /api/games/{gameId}/players/{playerId}/bots (removed or moved: the server answers 404)"));
  }

  [Fact]
  public void Report_a_route_moved_to_another_path()
  {
    AppApiCompatibility.Check(App, Server(AddBotRoute("/api/games/{gameId:int}/bots"), GetGameRoute))
      .Should().ContainSingle().Which.Request.Should().Be(AddBot.ToString());
  }

  [Fact]
  public void Report_a_route_that_no_longer_answers_the_method()
  {
    AppApiCompatibility.Check(App, Server(AddBotRoute() with { Method = "PUT" }, GetGameRoute))
      .Should().ContainSingle().Which.Problem.Should().Be("/api/games/{gameId}/players/{playerId}/bots no longer answers POST (only PUT)");
  }

  [Fact]
  public void Match_routes_whatever_their_route_value_names_and_constraints()
  {
    AppApiCompatibility.Check(App, Server(AddBotRoute("/API/Games/{id}/players/{seat:int}/bots"), GetGameRoute)).Should().BeEmpty();
  }

  [Fact]
  public void Report_a_body_field_the_server_no_longer_reads()
  {
    var body = new Dictionary<string, string> { ["team"] = "enum(NorthSouth|EastWest)" };

    AppApiCompatibility.Check(App, Server(AddBotRoute(body: body, required: new HashSet<string> { "team" }), GetGameRoute))
      .Should().ContainSingle().Which.Problem.Should().Be("the server no longer reads the body field level");
  }

  [Fact]
  public void Report_a_body_field_the_server_reads_as_another_type()
  {
    var body = new Dictionary<string, string> { ["team"] = "integer", ["level"] = "enum(Easy|Medium)" };

    AppApiCompatibility.Check(App, Server(AddBotRoute(body: body), GetGameRoute))
      .Should().ContainSingle().Which.Problem.Should().Be("the body field team is integer on the server, the app sends enum(NorthSouth|EastWest)");
  }

  [Fact]
  public void Report_an_enum_name_the_app_sends_and_the_server_dropped_but_not_one_it_added()
  {
    var dropped = new Dictionary<string, string> { ["team"] = "enum(NorthSouth|EastWest)", ["level"] = "enum(Easy)" };

    AppApiCompatibility.Check(App, Server(AddBotRoute(body: dropped), GetGameRoute)).Should().ContainSingle()
      .Which.Problem.Should().Be("the body field level is enum(Easy) on the server, the app sends enum(Easy|Medium)");
  }

  [Fact]
  public void Report_a_new_required_body_field_but_not_a_new_optional_one()
  {
    var body = new Dictionary<string, string>
    {
      ["team"] = "enum(NorthSouth|EastWest)", ["level"] = "enum(Easy|Medium)", ["seat"] = "integer", ["note"] = "string?",
    };

    AppApiCompatibility.Check(App, Server(AddBotRoute(body: body, required: new HashSet<string> { "team", "level", "seat" }), GetGameRoute))
      .Should().ContainSingle().Which.Problem.Should().Be("the server needs the body field seat, which the app does not send");
  }

  [Fact]
  public void Report_a_body_the_server_no_longer_reads()
  {
    var bodiless = AddBotRoute() with { Body = null, RequiredFields = new HashSet<string>() };

    AppApiCompatibility.Check(App, Server(bodiless, GetGameRoute))
      .Should().ContainSingle().Which.Problem.Should().Be("the server no longer reads the body the app sends");
  }

  [Fact]
  public void Report_a_header_the_server_requires_and_the_app_does_not_send()
  {
    var keyed = AddBotRoute(headers: [new ServerParam(Seat, true), new ServerParam("X-Hoss-Device", Required: true)]);

    AppApiCompatibility.Check(App, Server(keyed, GetGameRoute))
      .Should().ContainSingle().Which.Problem.Should().Be("the server needs the header X-Hoss-Device, which the app does not send");
  }

  [Fact]
  public void Let_the_server_read_an_optional_header_the_app_does_not_send()
  {
    var optional = AddBotRoute(headers: [new ServerParam(Seat, true), new ServerParam("X-Hoss-Device", Required: false)]);

    AppApiCompatibility.Check(App, Server(optional, GetGameRoute)).Should().BeEmpty();
  }

  [Fact]
  public void Report_a_query_value_the_server_no_longer_reads()
  {
    AppApiCompatibility.Check(App, Server(AddBotRoute(), GetGameRoute with { Query = [] }))
      .Should().ContainSingle().Which.Problem.Should().Be("the server no longer reads the query value playerId");
  }

  [Fact]
  public void Report_a_hub_method_the_server_dropped()
  {
    var server = new ServerApi([AddBotRoute(), GetGameRoute], [Hub with { Methods = [new HubCall("Watch", ["integer"])] }]);

    AppApiCompatibility.Check(App, server).Should().ContainSingle()
      .Which.Should().Be(new AppApiBreak("hub /hubs/game JoinGame", "the hub has no method JoinGame"));
  }

  [Fact]
  public void Report_a_hub_that_is_gone()
  {
    AppApiCompatibility.Check(App, new ServerApi([AddBotRoute(), GetGameRoute], []))
      .Should().ContainSingle().Which.Problem.Should().Be("no SignalR hub is mapped at /hubs/game");
  }

  [Fact]
  public void Fail_a_break_when_the_switch_is_on()
  {
    var verdict = AppApiCompatibility.Judge(AppApiCompatibility.Check(App, Server(GetGameRoute)), AppApiSwitch.On, "TestFlight build 6");

    verdict.Fails.Should().BeTrue();
    verdict.Report.Should().Contain("**on**").And.Contain($"| `{AddBot}` |");
  }

  [Fact]
  public void Only_report_a_break_when_the_switch_is_off()
  {
    var verdict = AppApiCompatibility.Judge(AppApiCompatibility.Check(App, Server(GetGameRoute)), AppApiSwitch.Off, "TestFlight build 6");

    verdict.Fails.Should().BeFalse();
    verdict.Report.Should().Contain("**off**").And.Contain("1 request(s) or read(s) of the released app would break").And.Contain($"| `{AddBot}` |");
  }

  [Fact]
  public void Pass_an_unchanged_api_with_the_switch_on()
  {
    var verdict = AppApiCompatibility.Judge(AppApiCompatibility.Check(App, Server(AddBotRoute(), GetGameRoute)), AppApiSwitch.On, "TestFlight build 6");

    verdict.Fails.Should().BeFalse();
    verdict.Report.Should().Contain("Every request of the released app still works on this server, and every field it reads is still sent.");
  }

  private static readonly AppRead ReadsTheGame = new("GET /api/games/{gameId}", new Dictionary<string, string>
  {
    ["gameId"] = "integer", ["stage"] = "enum(Lobby|Bidding)", ["trump"] = "enum(Clubs|Spades)?", ["lastHand"] = "object?",
    ["lastHand.points"] = "integer", ["players"] = "array(object)", ["players[].name"] = "string",
  });

  private static readonly AppRead ReadsTheProblem = new("problem", new Dictionary<string, string> { ["title"] = "string?" });

  private static readonly AppApiContract Reader = App with { Reads = [ReadsTheGame, ReadsTheProblem] };

  private static ServerApi Sending(IReadOnlyDictionary<string, string>? game = null, IReadOnlyDictionary<string, string>? problem = null) =>
    Server(AddBotRoute(), GetGameRoute with { Reply = game ?? new Dictionary<string, string>(ReadsTheGame.Fields) })
      with
      {
        Sends = new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
          ["problem"] = problem ?? new Dictionary<string, string> { ["title"] = "string?", ["detail"] = "string?" },
        },
      };

  private static Dictionary<string, string> GameSent(Action<Dictionary<string, string>> change)
  {
    var sent = new Dictionary<string, string>(ReadsTheGame.Fields);
    change(sent);
    return sent;
  }

  [Fact]
  public void Find_nothing_broken_when_the_server_sends_every_field_the_app_reads()
  {
    AppApiCompatibility.Check(Reader, Sending()).Should().BeEmpty();
  }

  [Fact]
  public void Let_the_server_send_a_new_field_the_app_does_not_read()
  {
    AppApiCompatibility.Check(Reader, Sending(GameSent(g => g["legalPlays"] = "array(card)?"))).Should().BeEmpty();
  }

  [Fact]
  public void Report_a_field_the_server_no_longer_sends()
  {
    AppApiCompatibility.Check(Reader, Sending(GameSent(g => g.Remove("players[].name")))).Should().ContainSingle()
      .Which.Should().Be(new AppApiBreak("reads GET /api/games/{gameId}", "the server no longer sends the field players[].name"));
  }

  [Fact]
  public void Report_a_renamed_field_as_one_the_server_no_longer_sends()
  {
    var renamed = GameSent(g =>
    {
      g.Remove("lastHand.points");
      g["lastHand.score"] = "integer";
    });

    AppApiCompatibility.Check(Reader, Sending(renamed)).Should().ContainSingle()
      .Which.Problem.Should().Be("the server no longer sends the field lastHand.points");
  }

  [Fact]
  public void Report_a_field_the_server_now_may_send_as_null()
  {
    AppApiCompatibility.Check(Reader, Sending(GameSent(g => g["gameId"] = "integer?"))).Should().ContainSingle()
      .Which.Problem.Should().Be("the field gameId is integer? on the server, the app reads integer");
  }

  [Fact]
  public void Report_an_enum_name_the_server_sends_and_the_app_does_not_know()
  {
    AppApiCompatibility.Check(Reader, Sending(GameSent(g => g["stage"] = "enum(Lobby|Bidding|Exchanging)"))).Should().ContainSingle()
      .Which.Problem.Should().Be("the field stage is enum(Lobby|Bidding|Exchanging) on the server, the app reads enum(Lobby|Bidding)");
  }

  [Fact]
  public void Report_a_reply_the_server_no_longer_sends()
  {
    var server = Sending() with { Sends = new Dictionary<string, IReadOnlyDictionary<string, string>>() };

    AppApiCompatibility.Check(Reader, server).Should().ContainSingle()
      .Which.Should().Be(new AppApiBreak("reads problem", "the server no longer sends problem"));
  }

  [Fact]
  public void Judge_a_missing_field_by_the_switch_like_a_request()
  {
    var breaks = AppApiCompatibility.Check(Reader, Sending(GameSent(g => g.Remove("gameId"))));

    AppApiCompatibility.Judge(breaks, AppApiSwitch.On, "TestFlight build 6").Fails.Should().BeTrue();
    var off = AppApiCompatibility.Judge(breaks, AppApiSwitch.Off, "TestFlight build 6");
    off.Fails.Should().BeFalse();
    off.Report.Should().Contain("| `reads GET /api/games/{gameId}` | the server no longer sends the field gameId |");
  }

  [Fact]
  public void Check_no_reads_for_a_baseline_recorded_before_reads_were()
  {
    AppApiCompatibility.Check(App with { Reads = null }, Server(AddBotRoute(), GetGameRoute)).Should().BeEmpty();
  }

  [Theory]
  [InlineData("off\n", AppApiSwitch.Off)]
  [InlineData("on\n", AppApiSwitch.On)]
  [InlineData("# The app is live: keep its requests working.\n\non\n", AppApiSwitch.On)]
  public void Read_the_switch(string text, AppApiSwitch expected)
  {
    AppApiSwitchFile.Parse(text).Should().Be(expected);
  }

  [Theory]
  [InlineData("")]
  [InlineData("yes\n")]
  [InlineData("# only a comment\n")]
  public void Refuse_a_switch_that_says_neither_on_nor_off(string text)
  {
    var read = () => AppApiSwitchFile.Parse(text);

    read.Should().Throw<FormatException>();
  }
}
