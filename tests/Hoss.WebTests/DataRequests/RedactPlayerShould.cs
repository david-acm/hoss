using Hoss.DataRequests;
using Hoss.Domain;
using Hoss.Features.PlaceBid;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.DependencyInjection;
using Polecat;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.DataRequests;

/// <summary>
/// <c>redact-player</c> (docs/data-requests.md): a person's name masked in their join event in every game of the rematch
/// chain, archived events included, each snapshot rebuilt; nothing else touched; a dry run changes nothing; a game still
/// in play is refused without --force; the report and the log never carry the name.
/// </summary>
public class RedactPlayerShould(AppFixture fixture) : IntegrationTest(fixture)
{
  private const string Removed = "Zebulon Quarrie";
  private const string Shown = "Player 3";
  private const int First = 610_001, Second = 610_002, Third = 610_003, Elsewhere = 610_009;

  private static readonly PlayerId Ann = new(1), Bob = new(2), Zeb = new(3), Dee = new(4);

  private PlayerRedaction Redaction => Host.Services.GetRequiredService<PlayerRedaction>();

  private IDocumentStore Store => Host.Services.GetRequiredService<IDocumentStore>();

  /// <summary>A table with the person on seat 2 (id 3), V1 joins (from before seat tokens) or V2 ones.</summary>
  private static object[] Seated(bool v2) =>
  [
    Join(Ann, "Ann", Team.NorthSouth, 0, v2), Join(Bob, "Bob", Team.EastWest, 1, v2),
    Join(Zeb, Removed, Team.NorthSouth, 2, v2), Join(Dee, "Dee", Team.EastWest, 3, v2),
    new V1.PlayerReady(Ann), new V1.PlayerReady(Bob), new V1.PlayerReady(Zeb), new V1.PlayerReady(Dee),
  ];

  private static object Join(PlayerId id, string name, Team team, int seat, bool v2) =>
    v2 ? new V2.PlayerJoinedV2(id, name, team, new Seat(seat), $"HASH{id.Value}") : new V1.PlayerJoined(id, name, team, new Seat(seat));

  private static object[] Dealt(bool v2) =>
  [
    .. Seated(v2),
    new V1.HandDealt(1, new Seat(1), Seat.All.ToDictionary(s => s, IReadOnlyList<Card> (s) => [.. Deck.All.Where((_, i) => i % Seat.Count == s.Number)])),
  ];

  private static object[] Won(bool v2) =>
  [
    .. Dealt(v2), new V1.BiddingWon(Ann, Bid.Hoss), new V1.PlayingAlone(Ann, new Seat(2)), new V1.TrumpSelected(Ann, Suit.Spades),
    new V1.PartnerCardAsked(Ann, PartnerCardRequest.Skip, null),
    new V1.HandScored(Team.NorthSouth, 12, new GameScore(31, 4)), new V1.GameWon(Team.NorthSouth),
  ];

  /// <summary>Three finished games of one night (first, its rematch, the rematch of that), and a game elsewhere.</summary>
  private async Task SeedTheNightAsync()
  {
    await Host.SeedGameAsync(First, [.. Won(v2: false), new V1.RematchStarted(new GameId(Second))]);
    await Host.SeedGameAsync(Second, [.. Won(v2: true), new V1.RematchStarted(new GameId(Third))]);
    await Host.SeedGameAsync(Third, Won(v2: true));
    await Host.SeedGameAsync(Elsewhere, Won(v2: true));
  }

  private async Task<IReadOnlyList<string>> RawEventsOf(int gameId)
  {
    await using var session = Store.QuerySession();
    return await session.AdvancedSql.QueryAsync<string>("select data from hoss.pc_events where stream_id = ?", default,
      GameId.StreamKeyFor(gameId));
  }

  private async Task<HossGame> FoldOf(int gameId)
  {
    await using var session = Store.QuerySession();
    var events = await session.Events.FetchStreamAsync(GameId.StreamKeyFor(gameId));
    return HossGame.Fold(null, events.Select(e => e.Data))!;
  }

  private Task<RedactionResult> RedactAsync(int gameId, TextWriter? output = null, bool dryRun = false, bool force = false) =>
    Redaction.RedactAsync(gameId, Removed, dryRun, force, output ?? TextWriter.Null);

  [Fact]
  public async Task Mask_the_name_in_the_join_of_every_game_of_the_rematch_chain()
  {
    await SeedTheNightAsync();

    (await RedactAsync(Second)).Should().Be(RedactionResult.Removed);

    foreach (var game in new[] { First, Second, Third })
    {
      (await RawEventsOf(game)).Should().NotContain(row => row.Contains("Zebulon"), $"game {game} is in the chain");
      (await SnapshotOf(game))!.Player(Zeb)!.Name.Should().Be(Shown);
    }
  }

  [Fact]
  public async Task Rebuild_each_snapshot_to_what_its_events_fold_to()
  {
    await SeedTheNightAsync();

    await RedactAsync(First);

    foreach (var game in new[] { First, Second, Third })
    {
      var snapshot = (await SnapshotOf(game))!;
      var fold = await FoldOf(game);
      snapshot.Players.Should().Equal(fold.Players);
      snapshot.RematchGameId.Should().Be(fold.RematchGameId);
      snapshot.Stage.Should().Be(fold.Stage);
    }
  }

  [Fact]
  public async Task Leave_the_other_seats_and_every_other_game_alone()
  {
    await SeedTheNightAsync();
    var before = await EventsOf(Second);

    await RedactAsync(Third);

    (await SnapshotOf(Second))!.Players.Where(p => p.Id != Zeb).Select(p => p.Name).Should().Equal("Ann", "Bob", "Dee");
    (await EventsOf(Second)).Should().BeEquivalentTo(
      before.Select(e => e is V2.PlayerJoinedV2 { PlayerId.Value: 3 } j ? j with { Name = Shown } : e),
      o => o.WithStrictOrdering().RespectingRuntimeTypes());
    (await RawEventsOf(Elsewhere)).Should().Contain(row => row.Contains("Zebulon"));
    (await SnapshotOf(Elsewhere))!.Player(Zeb)!.Name.Should().Be(Removed);
  }

  [Fact]
  public async Task Mask_archived_events_too()
  {
    await SeedTheNightAsync();
    await using (var session = Store.LightweightSession())
    {
      session.Events.ArchiveStream(GameId.StreamKeyFor(First));
      await session.SaveChangesAsync();
    }

    (await RedactAsync(Third)).Should().Be(RedactionResult.Removed);

    (await RawEventsOf(First)).Should().NotBeEmpty().And.NotContain(row => row.Contains("Zebulon"));
  }

  [Fact]
  public async Task Show_the_removed_name_as_removed_player_when_the_seat_name_is_taken_at_the_table()
  {
    await Host.SeedGameAsync(First,
    [
      .. Won(v2: true).Select(e => e is V2.PlayerJoinedV2 { PlayerId.Value: 1 } j ? j with { Name = "Player 3" } : e),
    ]);

    await RedactAsync(First);

    (await SnapshotOf(First))!.Player(Zeb)!.Name.Should().Be(Hoss.DataRequests.Redaction.Fallback);
  }

  [Fact]
  public async Task Change_nothing_on_a_dry_run()
  {
    await SeedTheNightAsync();
    using var output = new StringWriter();

    (await RedactAsync(Second, output, dryRun: true)).Should().Be(RedactionResult.DryRun);

    (await RawEventsOf(Second)).Should().Contain(row => row.Contains("Zebulon"));
    (await SnapshotOf(Second))!.Player(Zeb)!.Name.Should().Be(Removed);
    output.ToString().Should().Contain(First.ToString()).And.Contain(Second.ToString()).And.Contain(Third.ToString());
  }

  [Fact]
  public async Task Refuse_a_game_still_in_play_without_force()
  {
    await Host.SeedGameAsync(First, Dealt(v2: false));

    (await RedactAsync(First)).Should().Be(RedactionResult.StillInPlay);

    (await SnapshotOf(First))!.Player(Zeb)!.Name.Should().Be(Removed);
    (await RawEventsOf(First)).Should().Contain(row => row.Contains("Zebulon"));
  }

  [Fact]
  public async Task Remove_the_name_from_a_game_in_play_with_force_and_let_the_game_go_on()
  {
    await Host.SeedGameAsync(First, Dealt(v2: false));

    (await RedactAsync(First, force: true)).Should().Be(RedactionResult.Removed);

    // Bob dealt, so seat 2 (the removed name's seat) bids first.
    await TrackAsync(() => Host.Scenario(s =>
    {
      s.Post.Json(new BidRequest(Bid.One)).ToUrl($"/api/games/{First}/players/{Zeb.Value}/bids");
      s.StatusCodeShouldBeOk();
    }));
    var game = (await SnapshotOf(First))!;
    game.Player(Zeb)!.Name.Should().Be(Shown);
    await using var session = Store.QuerySession();
    game.Version.Should().Be((await session.Events.FetchStreamStateAsync(GameId.StreamKeyFor(First)))!.Version);
  }

  [Fact]
  public async Task Report_game_codes_and_seats_but_never_the_name()
  {
    await SeedTheNightAsync();
    using var output = new StringWriter();

    await RedactAsync(Second, output);

    output.ToString().Should().Contain(Second.ToString()).And.Contain("seat").And.NotContain("Zebulon").And.NotContain("Quarrie");
    Logs.All.SelectMany(e => e.Properties.Values).Select(v => v?.ToString() ?? "")
      .Should().NotContain(v => v.Contains("Zebulon"));
  }

  [Fact]
  public async Task Say_when_nobody_by_that_name_sits_in_the_game()
  {
    await Host.SeedGameAsync(First, Won(v2: true));
    using var output = new StringWriter();

    (await Redaction.RedactAsync(First, "Nobody Here", dryRun: false, force: false, output)).Should().Be(RedactionResult.PlayerNotFound);

    output.ToString().Should().NotContain("Nobody");
  }

  [Fact]
  public async Task Say_when_there_is_no_such_game() =>
    (await RedactAsync(Elsewhere)).Should().Be(RedactionResult.GameNotFound);
}
