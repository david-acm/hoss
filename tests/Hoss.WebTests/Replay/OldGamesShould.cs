using System.Text.Json.Nodes;
using Hoss.Domain;
using Hoss.Features.GetGame;
using Hoss.Features.PlaceBid;
using Hoss.Features.PlayCard;
using Hoss.Tests.Replay;
using Hoss.WebTests.Harness;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using Wolverine;

namespace Hoss.WebTests.Replay;

/// <summary>
/// Games stored by earlier versions (tests/Hoss.Tests/Replay/Samples), put into the database row by row as those versions left
/// them: the store must rebuild them and their players must be able to go on. The state after every single event is
/// checked without a database, by <c>Hoss.Tests/Replay/ReplayShould</c>.
/// </summary>
public class OldGamesShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const string GameClass = "Hoss.Domain.HossGame, Hoss";

  private readonly AppFixture _app = fixture;

  public static TheoryData<string> Whole => [.. Samples.All.Where(name => name.EndsWith("/whole-game", StringComparison.Ordinal))];

  /// <summary>Every game stopped in a trick, and one where a Hoss waits: there the server waits out its real 3 seconds to answer.</summary>
  public static TheoryData<string> Stopped =>
    [.. Samples.All.Where(name => name.EndsWith("/stopped-in-a-trick", StringComparison.Ordinal)), "app-store-1.0/stopped-at-a-hoss"];

  [Theory, MemberData(nameof(Whole))]
  public async Task Rebuild_from_their_events(string sample)
  {
    var stored = Samples.Load(sample);
    await PutAsync(stored, snapshot: false);

    await Host.Services.GetRequiredService<IDocumentStore>().Advanced.RebuildSingleStreamAsync<HossGame>(stored.Stream);

    (await EventsOf(GameIdOf(stored))).Should().HaveCount(stored.Events.Count, "the store leaves out an event whose class it does not find");
    Differences.Between(stored.FinalState, await SnapshotRowAsync(stored.Stream), Samples.FieldsKept(sample)).Should().BeEmpty();
  }

  [Theory, MemberData(nameof(Stopped))]
  public async Task Go_on_with_the_next_move(string sample)
  {
    var stored = Samples.Load(sample);
    await PutAsync(stored, snapshot: true);
    var gameId = GameIdOf(stored);
    var before = (await SnapshotOf(gameId))!;
    foreach (var player in before.Players.Where(p => p.SeatTokenHash is not null))
      Host.Seats().Remember(gameId, player.Id.Value, Samples.TokenOf(player.Name));

    // A player who left comes back; otherwise a person whose move it is passes on the Hoss, or plays a card.
    var next = before.Players.FirstOrDefault(p => p.Waiting) ?? before.Players.First(p => p.IsPerson && before.ToMove.Contains(p.Seat));
    var seat = $"/api/games/{gameId}/players/{next.Id.Value}";
    await Host.TrackActivity(TimeSpan.FromSeconds(60)).ExecuteAndWaitAsync((IMessageContext _) => Host.Scenario(s =>
    {
      if (next.Waiting)
        s.Post.Url($"{seat}/return");
      else if (before.Stage == GameStage.Bidding)
        s.Post.Json(new BidRequest(Bid.Pass)).ToUrl($"{seat}/bids");
      else
        s.Post.Json(new CardRequest(before.CurrentTrick!.LegalPlays(before.Hands[next.Seat])[0])).ToUrl($"{seat}/cards");
      s.StatusCodeShouldBeOk();
    }));

    var after = (await SnapshotOf(gameId))!;
    after.Version.Should().BeGreaterThan(before.Version);
    (await EventsOf(gameId)).Should().HaveCount((int)after.Version);
    var view = (await Host.GetAsJson<GameResponse>($"/api/games/{gameId}?playerId=1"))!;
    (view.Stage, view.Players.Count).Should().Be((after.Stage, 4));
  }

  [Fact]
  public async Task Be_what_the_database_holds()
  {
    // The samples are written without a database. This is why that is enough: stored for real, the rows hold the same.
    const string sample = "2026-12-26/whole-game";
    var stored = Samples.Load(sample);
    await PutAsync(stored, snapshot: false);
    var events = await EventsOf(GameIdOf(stored));
    await _app.ResetAsync();

    await using (var session = Host.Services.GetRequiredService<IDocumentStore>().LightweightSession())
    {
      session.Events.StartStream<HossGame>(stored.Stream, events);
      await session.SaveChangesAsync();
    }

    var rows = await RowsAsync("SELECT type, dotnet_type, data FROM hoss.pc_events WHERE stream_id = @stream ORDER BY version", stored.Stream);
    rows.Select(r => (r[0], r[1])).Should().Equal(stored.Events.Select(e => (e.Alias, stored.DotNetTypes[e.Alias])));
    rows.Zip(stored.Events).SelectMany(e => Differences.Between(JsonNode.Parse(e.Second.Data), JsonNode.Parse(e.First[2]), Samples.EventFieldsKept(sample), e.Second.Alias)).Should().BeEmpty();
    Differences.Between(stored.FinalState, await SnapshotRowAsync(stored.Stream), Samples.FieldsKept(sample)).Should().BeEmpty();
  }

  private static int GameIdOf(StoredSample sample) => sample.FinalState["gameId"]!.GetValue<int>();

  /// <summary>Writes the rows an earlier version left: the stream, its events and, when asked, the saved game.</summary>
  private async Task PutAsync(StoredSample sample, bool snapshot)
  {
    await using var connection = new SqlConnection(_app.ConnectionString);
    await connection.OpenAsync();
    await RunAsync("INSERT hoss.pc_streams (id, type, version) VALUES (@stream, 'HossGame', @version)",
      ("@stream", sample.Stream), ("@version", sample.Events.Count));
    foreach (var (e, i) in sample.Events.Select((e, i) => (e, i)))
      await RunAsync("INSERT hoss.pc_events (id, stream_id, version, data, type, dotnet_type) VALUES (NEWID(), @stream, @version, @data, @type, @class)",
        ("@stream", sample.Stream), ("@version", i + 1), ("@data", e.Data), ("@type", e.Alias), ("@class", sample.DotNetTypes[e.Alias]));
    if (snapshot)
      await RunAsync("INSERT hoss.pc_doc_hossgame (id, data, version, dotnet_type) VALUES (@stream, @data, @version, @class)",
        ("@stream", sample.Stream), ("@data", sample.FinalState.ToJsonString()), ("@version", sample.Events.Count), ("@class", GameClass));

    async Task RunAsync(string sql, params (string Name, object Value)[] values)
    {
      await using var command = new SqlCommand(sql, connection);
      foreach (var (name, value) in values)
        command.Parameters.AddWithValue(name, value);
      await command.ExecuteNonQueryAsync();
    }
  }

  private async Task<JsonNode?> SnapshotRowAsync(string stream) =>
    JsonNode.Parse((await RowsAsync("SELECT data FROM hoss.pc_doc_hossgame WHERE id = @stream", stream)).Single()[0]);

  private async Task<IReadOnlyList<string[]>> RowsAsync(string sql, string stream)
  {
    await using var connection = new SqlConnection(_app.ConnectionString);
    await connection.OpenAsync();
    await using var command = new SqlCommand(sql, connection);
    command.Parameters.AddWithValue("@stream", stream);
    await using var reader = await command.ExecuteReaderAsync();
    var rows = new List<string[]>();
    while (await reader.ReadAsync())
      rows.Add([.. Enumerable.Range(0, reader.FieldCount).Select(reader.GetString)]);
    return rows;
  }
}
