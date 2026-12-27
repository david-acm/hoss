using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Hoss.Domain;
using Hoss.Domain.Bots;
using Hoss.Tests.Replay;
using Microsoft.Data.SqlClient;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// One table played through two versions of the server at once, over HTTP, as pages do. The requests are written out as JSON
/// here, not taken from the slices' records: they are what both versions accept (ADR 0009). After every move
/// <see cref="CheckAsync"/> holds the saved game against its events.
/// </summary>
public sealed partial class SharedTable(ChaosAppFixture app, PreviousServer previous)
{
  private readonly Dictionary<int, string> _tokens = [];
  private readonly HashSet<string> _keptByPrevious = [], _keptByNew = [];   // the saved game's fields
  private readonly HashSet<string> _unknown = [];
  private readonly List<(long Version, bool ByPrevious, string Difference)> _differences = [];

  public int GameId { get; private set; }

  // --- The moves ---

  public async Task CreateAsync(bool onPrevious) => GameId = (await PostAsync(onPrevious, "/api/games", 0, null))["gameId"]!.GetValue<int>();

  public async Task JoinAsync(bool onPrevious, string name, Team team) =>
    Sit(await PostAsync(onPrevious, $"/api/games/{GameId}/players", 0, new { name, team = $"{team}" }));

  public async Task PlayWithBotsAsync(bool onPrevious)
  {
    var seat = await PostAsync(onPrevious, "/api/games/with-bots", 0, new { name = "Ann", level = "Easy", team = "NorthSouth" });
    GameId = seat["gameId"]!.GetValue<int>();
    Sit(seat);
  }

  private void Sit(JsonNode seat) => _tokens[seat["playerId"]!.GetValue<int>()] = seat["seatToken"]!.GetValue<string>();

  /// <summary>A move without a body: ready, leave, return, rematch.</summary>
  public Task<JsonNode> PressAsync(bool onPrevious, int player, string button) => PostAsync(onPrevious, Seat(player, button), player, null);

  public Task StandInAsync(bool onPrevious, int by, Seat seat) =>
    PostAsync(onPrevious, Seat(by, "replace-with-bot"), by, new { seat = seat.Number, level = "Easy" });

  /// <summary>A page reads the table, and must find it at the version just saved.</summary>
  public async Task OpenAsync(bool onPrevious, int player)
  {
    var saved = await ReadAsync();
    using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/games/{GameId}?playerId={player}");
    var page = await SendAsync(onPrevious, request, player, "");
    page["version"]!.GetValue<long>().Should().BeGreaterThanOrEqualTo(saved.Version, $"a page of the {Version(onPrevious)} version shows the table as it is");
  }

  /// <summary>Everyone's next game: the rematch of this one, where they sit as before.</summary>
  public async Task RematchAsync(bool onPrevious, int player) =>
    GameId = (await PressAsync(onPrevious, player, "rematch"))["rematchGameId"]!.GetValue<int>();

  /// <summary>What <paramref name="player"/>'s page may do now, one of the legal moves by chance.</summary>
  /// <param name="hosses">One in how many bids is a Hoss, where it may be.</param>
  /// <param name="pass">A bid is a pass, where it may be.</param>
  public Task MoveAsync(bool onPrevious, HossGame game, SeatedPlayer player, Random dice, int hosses = 20, bool pass = false)
  {
    var view = BotView.For(game, player.Seat) ?? throw new InvalidOperationException($"Seat {player.Seat} has no move in {game.Stage}.");
    var id = player.Id.Value;
    return view.Decision switch
    {
      BotDecision.Deal => PostAsync(onPrevious, $"/api/games/{GameId}/hands", id, new { playerId = id }),
      BotDecision.Bid => PostAsync(onPrevious, Seat(id, "bids"), id, new { bid = $"{Bid()}" }),
      BotDecision.NameTrump => PostAsync(onPrevious, Seat(id, "trump"), id, new { suit = $"{OneOf(Enum.GetValues<Suit>())}" }),
      BotDecision.AskPartner => PostAsync(onPrevious, Seat(id, "partner-card"), id, Ask()),
      BotDecision.GiveCard => PostAsync(onPrevious, Seat(id, "given-card"), id, new { card = $"{OneOf(view.Hand)}" }),
      BotDecision.Play => PostAsync(onPrevious, Seat(id, "cards"), id, new { card = $"{OneOf(view.LegalPlays)}" }),
      _ => throw new InvalidOperationException($"No request for {view.Decision}."),
    };

    T OneOf<T>(IReadOnlyList<T> choices) => choices.Count > 0 ? choices[dice.Next(choices.Count)]
      : throw new InvalidOperationException($"The new version finds no legal move for seat {player.Seat} in {game.Stage} at version {game.Version}. {string.Join("; ", Broken)}");

    // Low numbers, so hands are made and the game ends; a Hoss now and then, for the partner's card, and many of those doubled.
    Bid Bid() => pass && view.LegalBids.Contains(Domain.Bid.Pass) ? Domain.Bid.Pass
      : view.LegalBids.Contains(Domain.Bid.Hoss) && dice.Next(hosses) == 0 ? Domain.Bid.Hoss
      : view.LegalBids.Contains(Domain.Bid.Pass) && dice.Next(3) > 0 ? Domain.Bid.Pass
      : view.LegalBids.First(bid => bid != Domain.Bid.Pass);

    object Ask() => dice.Next(3) switch
    {
      0 => new { request = "Skip" },
      1 => new { request = "BestCard", discard = $"{OneOf(view.Hand)}" },
      _ => new { request = "BestOf", suit = $"{OneOf(Enum.GetValues<Suit>())}", discard = $"{OneOf(view.Hand)}" },
    };
  }

  /// <summary>Asks the previous version what <paramref name="player"/>, who is to move, may do: a rule only one of the two has shows here.</summary>
  public async Task MayDoTheSameAsync(HossGame game, SeatedPlayer player)
  {
    using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/games/{GameId}?playerId={player.Id.Value}");
    var page = await SendAsync(onPrevious: true, request, player.Id.Value, "");
    var view = BotView.For(game, player.Seat)!;
    var (previously, now) = game.Stage == GameStage.Bidding
      ? (Names("legalBids"), view.LegalBids.Select(bid => $"{bid}"))
      : (Names("legalPlays"), view.LegalPlays.Select(card => $"{card}"));
    if (!previously.Order().SequenceEqual(now.Order()))
      throw new InvalidOperationException($"The two versions let seat {player.Seat} do different things in {game.Stage} at version {game.Version}: "
        + $"the previous one {string.Join(", ", previously)}; the new one {string.Join(", ", now)}. {string.Join("; ", Broken)}");

    string[] Names(string list) => [.. page[list]!.AsArray().Select(name => $"{name}")];
  }

  private string Seat(int player, string action) => $"/api/games/{GameId}/players/{player}/{action}";

  private async Task<JsonNode> PostAsync(bool onPrevious, string path, int player, object? body)
  {
    using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = body is null ? null : JsonContent.Create(body) };
    return await SendAsync(onPrevious, request, player, body is null ? "" : JsonSerializer.Serialize(body));
  }

  private async Task<JsonNode> SendAsync(bool onPrevious, HttpRequestMessage request, int player, string body)
  {
    if (_tokens.TryGetValue(player, out var token))
      request.Headers.Add(SeatToken.Header, token);
    using var own = onPrevious ? null : app.Host.Server.CreateClient();
    using var answer = await (own ?? previous.Http).SendAsync(request);
    var text = await answer.Content.ReadAsStringAsync();
    if (!answer.IsSuccessStatusCode)
      throw new InvalidOperationException($"The {Version(onPrevious)} version answered {(int)answer.StatusCode} to {request.Method} {request.RequestUri} {body}, "
        + $"at a table both versions move: {text}{(onPrevious ? $"\nIts log:\n{previous.Log}" : "")}");
    return JsonNode.Parse(text)!;
  }

  public static string Version(bool previous) => previous ? "previous" : "new";

  // --- The table as the database holds it ---

  /// <summary>The saved game, as the new version reads it.</summary>
  public async Task<HossGame> ReadAsync() => HossStore.Instance.Read<HossGame>((await SavedAsync()).ToJsonString());

  /// <summary>Waits until the saved game is as <paramref name="ready"/> says, and returns it.</summary>
  public async Task<HossGame> UntilAsync(Func<HossGame, bool> ready, TimeSpan patience, string waitingFor)
  {
    var clock = Stopwatch.StartNew();
    while (true)
    {
      var game = await ReadAsync();
      if (ready(game))
        return game;
      if (clock.Elapsed > patience)
        throw new TimeoutException($"Nothing happened for {patience.TotalSeconds:0} s while the table waited for {waitingFor}, at version {game.Version} "
          + $"({game.Stage}).\nThe previous version's log:\n{previous.Log}");
      await Task.Delay(50);   // the other version runs in its own process, so nothing here can signal its commit
    }
  }

  /// <summary>
  /// Folds the events of the saved game and notes every field where it is not what they make it; <see cref="Broken"/> says
  /// which matter. Call it after each move, saying which version made it.
  /// </summary>
  public async Task<HossGame> CheckAsync(bool byPrevious)
  {
    var saved = await SavedAsync();   // before the events: a bot's move in between only adds some
    var version = saved["version"]!.GetValue<long>();
    var events = await EventsAsync(version);
    var game = HossGame.Fold(null, events) with { Version = version };
    var expected = HossStore.Instance.WriteObject(game);

    _keptByNew.UnionWith(Differences.Fields(expected));
    if (byPrevious)
    {
      _keptByPrevious.UnionWith(Differences.Fields(saved));
      if (Unknown(saved) is { } unknown)
        _unknown.Add(unknown);
    }

    var asRead = HossStore.Instance.WriteObject(HossStore.Instance.Read<HossGame>(saved.ToJsonString()));
    _differences.AddRange(Differences.Between(expected, asRead, _keptByNew).Select(difference => (version, byPrevious, difference)));
    return game;
  }

  /// <summary>
  /// What went wrong with the saved game. A field only the new version keeps is left out: the previous one drops it when it
  /// saves, whatever the change does. It matters when a later move goes wrong for it, and that shows in the other fields.
  /// </summary>
  public IReadOnlyList<string> Broken =>
  [
    .. _differences.Where(d => _keptByPrevious.Contains(Index().Replace(d.Difference[..d.Difference.IndexOf(": ", StringComparison.Ordinal)], "[]")))
      .Select(d => $"at version {d.Version}, saved by the {Version(d.ByPrevious)} version, {d.Difference.Replace("recorded", "its events make it").Replace("today", "it says")}"),
    .. _unknown.Select(unknown => $"the previous version saves a field that the new one does not read: {unknown}"),
  ];

  /// <summary>The first field of a saved game that the new version would leave unread; null when it reads them all.</summary>
  private static string? Unknown(JsonNode saved)
  {
    try
    {
      saved.Deserialize<HossGame>(EveryField);
      return null;
    }
    catch (JsonException e)
    {
      return e.Message;
    }
  }

  private static readonly JsonSerializerOptions EveryField = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

  private async Task<JsonNode> SavedAsync()
  {
    var rows = await RowsAsync("SELECT data FROM hoss.pc_doc_hossgame WHERE id = @stream");
    return JsonNode.Parse(rows.Single()[0])!;
  }

  private async Task<IReadOnlyList<object>> EventsAsync(long upTo)
  {
    var rows = await RowsAsync("SELECT dotnet_type, data FROM hoss.pc_events WHERE stream_id = @stream ORDER BY version");
    rows.Count.Should().BeGreaterThanOrEqualTo((int)upTo);
    return [.. rows.Take((int)upTo).Select(row => HossStore.Instance.Read(
      HossStore.Instance.TypeOf(row[0]) ?? throw new InvalidOperationException($"The new version has no class for a stored {row[0]}: the game goes on without that event."), row[1]))];
  }

  private async Task<IReadOnlyList<string[]>> RowsAsync(string sql)
  {
    await using var connection = new SqlConnection(app.ConnectionString);
    await connection.OpenAsync();
    await using var command = new SqlCommand(sql, connection);
    command.Parameters.AddWithValue("@stream", Domain.GameId.StreamKeyFor(GameId));
    await using var reader = await command.ExecuteReaderAsync();
    var rows = new List<string[]>();
    while (await reader.ReadAsync())
      rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(reader.GetString)]);
    return rows;
  }

  [GeneratedRegex(@"\[\d+\]")]
  private static partial Regex Index();
}
