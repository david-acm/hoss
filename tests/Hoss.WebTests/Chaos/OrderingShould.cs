using Hoss.Domain;
using Hoss.Features;
using Hoss.WebTests.Harness;
using Hoss.WebTests.Harness.Chaos;
using static Hoss.Domain.HossEvents;

namespace Hoss.WebTests.Chaos;

/// <summary>
/// Real-time ordering and convergence on Blazor Server (#94). A push carries a view, but the pages ignore it and re-read
/// the game (<c>Game.razor</c>, <c>Lobby.razor</c>); <see cref="Hoss.Ui.GameSession"/> drops a re-read older than the view
/// it shows. These experiments reorder, duplicate and hold pushes and re-reads, overlap them with the player's own
/// commands, and move the page to a rematch while the old game is still answering: every player must end on the
/// server's newest table, and no page may ever show an older one than it already showed.
/// </summary>
[Trait("Category", "Chaos")]
public class OrderingShould(ChaosAppFixture fixture) : ChaosExperiment(fixture)
{
  private const int Seeded = 949_494;

  // 1. A game's first push is held after its view was built; the next push overtakes it, then it goes out.
  [Fact]
  public async Task Keep_the_newer_table_when_an_older_push_arrives_after_a_newer_one()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    long older, newer;
    using (var first = Pushes.Hold(gameId))
    {
      await bob.ReadyAsync();
      await first.Reached;
      older = (await ReadServerAsync(gameId)).Version;
      await bob.AddBotAsync(Team.NorthSouth, BotLevel.Easy);
      newer = (await ReadServerAsync(gameId)).Version;
      await SentAsync(gameId, newer);                  // the second push overtook the held one
      await ConvergeAsync(gameId, ann, bob);
    }

    await SentAsync(gameId, older);
    Pushes.SentFor(gameId).TakeLast(2).Should().Equal([newer, older], "the held push left after the newer one");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // 2. Every push goes out twice.
  [Fact]
  public async Task Show_the_same_table_when_every_push_arrives_twice()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Pushes.Duplicate(gameId);
    var heard = ann.PushesReceived;
    var sent = Pushes.SentFor(gameId).Count;

    await TrackAsync(() => bob.ReadyAsync());
    await TrackAsync(() => bob.AddBotAsync(Team.NorthSouth, BotLevel.Easy));

    Pushes.SentFor(gameId).Count.Should().Be(sent + 4, "two changes, each pushed twice");
    await ann.WaitForPushesAsync(heard + 4);
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // 3. A push's re-read is held while a newer re-read completes. The SignalR client hands one connection's pushes to the
  // page one at a time (it awaits each handler), so the newer push waits behind the held re-read; the newer read that
  // overtakes it is Ann's own command's.
  [Theory]
  [InlineData(false)]
  [InlineData(true)]   // #405: with the push's view applied where safe, a lobby push still re-reads
  public async Task Drop_a_held_reread_that_comes_back_after_a_newer_one(bool applyPushes)
  {
    var (gameId, ann, bob) = await LobbyAsync(applyPushes);
    using var held = ann.Http.HoldResponse(ClientHttpFaults.GameRead(gameId));
    var heard = ann.PushesReceived;

    await TrackAsync(() => bob.ReadyAsync());          // its push makes Ann re-read: held
    await held.Reached;
    await TrackAsync(() => bob.AddBotAsync(Team.NorthSouth, BotLevel.Easy));
    ann.PushesReceived.Should().Be(heard + 1, "the newer push waits for the held one's handler");
    await ann.AddBotAsync(Team.EastWest, BotLevel.Easy);   // Ann's own command's re-read gets through
    var newer = ann.Session.Game!.Version;
    newer.Should().Be((await ReadServerAsync(gameId)).Version);

    await ReleaseAndWaitAsync(ann, held);

    ann.Session.Game!.Version.Should().Be(newer, "the older re-read is dropped");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // 4. Three overlapping re-reads, after Ann's own command, after a push and after a hub reconnect, come back newest first.
  [Theory]
  [InlineData(false)]
  [InlineData(true)]   // #405: with the push's view applied where safe, a lobby push still re-reads
  public async Task Keep_the_newest_table_when_three_overlapping_rereads_come_back_in_reverse_order(bool applyPushes)
  {
    var (gameId, ann, bob) = await LobbyAsync(applyPushes);
    var ownPush = Pushes.Hold(gameId);                 // Ann's own command's push waits, so her first read is her own
    var own = ann.Http.HoldResponse(ClientHttpFaults.GameRead(gameId));
    var ready = ann.ReadyAsync();
    await own.Reached;
    await ownPush.Reached;

    var pushed = ann.Http.HoldResponse(ClientHttpFaults.GameRead(gameId));
    await bob.AddBotAsync(Team.NorthSouth, BotLevel.Easy);
    await pushed.Reached;                              // the bot's push made Ann re-read

    var missed = Pushes.Hold(gameId);                  // a change Ann's dropped hub never told her of
    var reconnected = ann.Http.HoldResponse(ClientHttpFaults.GameRead(gameId));
    await bob.AddBotAsync(Team.EastWest, BotLevel.Easy);
    await missed.Reached;
    var catchUp = ann.RefreshAsync();                  // the hub's reconnect raises GameChanged: the page re-reads (GameHubClient.RejoinAsync)
    await reconnected.Reached;
    var newest = (await ReadServerAsync(gameId)).Version;

    await ReleaseAndWaitAsync(ann, reconnected);
    await catchUp;
    await ReleaseAndWaitAsync(ann, pushed);
    own.Release();
    await ready;
    ownPush.Release();
    missed.Release();

    ann.Session.Game!.Version.Should().Be(newest);
    ann.Shown.Select(s => s.Version).Should().BeInAscendingOrder("no re-read put Ann's table back in time");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // 5. Ann's own command fails while Bob's change is pushed to her: her table keeps his change and her error shows.
  [Fact]
  public async Task Keep_a_pushed_change_and_show_the_error_when_the_own_command_is_rejected()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    await TrackAsync(() => ann.ReadyAsync());

    await CommandMeetsAPushAsync(gameId, ann, bob, ClientHttpFaults.Command("ready"));

    ann.Session.Error.Should().Be("You're already ready.");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  [Fact]
  public async Task Keep_a_pushed_change_and_show_the_error_when_the_own_command_fails_on_the_server()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Commits.FailWithDatabaseError(gameId);

    await CommandMeetsAPushAsync(gameId, ann, bob, ClientHttpFaults.Command("ready"));

    Commits.FailuresFor(gameId).Should().Be(1);
    ann.Session.Error.Should().Be("The game server is busy. Try again in a moment.", "a database error is a 503 since #96");
    ann.Session.Me!.Ready.Should().BeFalse("nothing of the failed command was written");
    await AssertSteadyStateAsync(gameId, [ann, bob], injectedServerErrors: 1);
  }

  [Fact]
  public async Task Keep_a_pushed_change_when_the_own_command_wins_on_its_third_try()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    Commits.FailWithConcurrencyConflict(gameId, times: 2);
    var readies = 0;

    // The second 409 is held on its way back, so Bob's change lands between Ann's tries.
    await CommandMeetsAPushAsync(gameId, ann, bob, r => ClientHttpFaults.Command("ready")(r) && ++readies == 2);

    Commits.FailuresFor(gameId).Should().Be(2);
    ann.Session.Error.Should().BeNull("a command that lost two races is sent again and goes through (#95)");
    ann.Session.Me!.Ready.Should().BeTrue();
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // 6. Game end: the last card's push is held while the push of a later change (the rematch) lands.
  [Fact]
  public async Task Show_the_winner_on_every_seat_when_the_last_cards_push_arrives_late()
  {
    var players = await SeatEveryoneAsync(
    [
      .. Harness.Seeded.Dealt,
      new V1.BiddingWon(Harness.Seeded.Ann, Bid.One), new V1.TrumpSelected(Harness.Seeded.Ann, Suit.Spades),
      new V1.HandScored(Team.NorthSouth, 30, new GameScore(30, 0)),   // North-South one hand from 31
    ]);
    var last = await PlayToTheLastCardAsync(players);

    int rematch;
    using (var lastPush = Pushes.Hold(Seeded))
    {
      await last.MoveAsync();
      await lastPush.Reached;
      (await LedgerAsync(Seeded)).Count<V1.GameWon>().Should().Be(1, "the seeded deal ends the game on its last card");

      rematch = await last.RematchAsync() ?? throw new InvalidOperationException(last.Session.Error);
      await ConvergeAsync(Seeded, players);            // through the rematch's push, which overtook the held one
    }

    await ConvergeAsync(Seeded, players);
    foreach (var player in players)
    {
      player.View!.Stage.Should().Be(GameStage.Finished, $"{player.Name}'s page shows the game won");
      player.Session.Game!.Winner.Should().Be(Team.NorthSouth);
      player.Session.Game.RematchGameId.Should().Be(rematch);
    }

    await AssertSteadyStateAsync(Seeded, players);
  }

  // 7. Rematch: a re-read (and a push) of the old game come back after the page moved to the new game.
  [Fact]
  public async Task Stay_on_the_rematch_when_the_old_games_reread_comes_back_after_the_move()
  {
    var players = await SeatEveryoneAsync(Harness.Seeded.Won);
    var (ann, bob) = (players[0], players[1]);
    using var oldPush = Pushes.Hold(Seeded);
    using var oldRead = bob.Http.HoldResponse(ClientHttpFaults.GameRead(Seeded));

    var rematch = await ann.RematchAsync() ?? throw new InvalidOperationException(ann.Session.Error);
    await oldPush.Reached;                             // Bob hears of it late
    var inFlight = bob.RefreshAsync();                 // an earlier push's re-read of the old game, still on the wire
    await oldRead.Reached;
    (await bob.RematchAsync()).Should().Be(rematch);   // PLAY AGAIN, then the page moves to the new lobby
    await bob.OpenAsync(rematch, bob.PlayerId);
    await ann.OpenAsync(rematch, ann.PlayerId);

    oldPush.Release();
    await ReleaseAndWaitAsync(bob, oldRead);
    await inFlight;

    bob.Session.Game!.GameId.Should().Be(rematch, "Bob's page is at the rematch, and the old game's late answer must not replace it");
    bob.View!.Stage.Should().Be(GameStage.Lobby);
    await AssertSteadyStateAsync(rematch, [ann, bob]);
  }

  // 8. Does Wolverine run one game's GameChanged pushes in parallel? (verified, not assumed)
  [Fact]
  public async Task Push_a_later_change_while_an_earlier_push_of_the_same_game_waits_to_load()
  {
    var (gameId, ann, bob) = await LobbyAsync();
    var started = Notifications.StartedFor(gameId, ChaosChain.Push);
    long newer;
    using (var first = Notifications.Hold(gameId, ChaosChain.Push))
    {
      await bob.ReadyAsync();
      await first.Reached;
      await bob.AddBotAsync(Team.NorthSouth, BotLevel.Easy);
      newer = (await ReadServerAsync(gameId)).Version;
      await SentAsync(gameId, newer);                  // not queued behind the held one
      Notifications.StartedFor(gameId, ChaosChain.Push).Should().Be(started + 2, "both pushes of the game run at once");
    }

    await ann.WaitForPushesAsync(ann.PushesReceived + 1);
    Pushes.SentFor(gameId).TakeLast(2).Should().Equal([newer, newer], "the held push loads the snapshot when it runs: the newer table");
    await AssertSteadyStateAsync(gameId, [ann, bob]);
  }

  // --- Helpers ---

  /// <summary>
  /// Ann's ready, its response (the one <paramref name="held"/> picks) held on its way back while Bob readies and his push
  /// reaches Ann's page; then the response arrives. Ann's table shows Bob ready whatever her command's outcome.
  /// </summary>
  private async Task CommandMeetsAPushAsync(int gameId, ChaosPlayer ann, ChaosPlayer bob, Func<HttpRequestMessage, bool> held)
  {
    using var response = ann.Http.HoldResponse(held);
    var command = ann.ReadyAsync();
    await response.Reached;

    await TrackAsync(() => bob.ReadyAsync());
    await ConvergeAsync(gameId, ann);                  // Bob's push reached Ann while her command waits
    ann.Session.Game!.Players.Single(p => p.PlayerId == bob.PlayerId).Ready.Should().BeTrue();

    response.Release();
    await command;
    ann.Session.Game!.Players.Single(p => p.PlayerId == bob.PlayerId).Ready.Should().BeTrue("the pushed change stays");
  }

  /// <summary>Releases <paramref name="hold"/> (a held re-read) and waits until the player's session has taken its answer.</summary>
  private static async Task ReleaseAndWaitAsync(ChaosPlayer player, ChaosHold hold)
  {
    using var window = new CancellationTokenSource(ChaosHold.Patience);
    var changed = player.NextChangeAsync(window.Token);
    hold.Release();
    await changed;
  }

  /// <summary>Waits (on push attempts, within <see cref="ChaosHold.Patience"/>) until a view at <paramref name="version"/> left for the game.</summary>
  private async Task SentAsync(int gameId, long version)
  {
    using var window = new CancellationTokenSource(ChaosHold.Patience);
    while (true)
    {
      var attempted = Pushes.NextAttemptAsync(window.Token);
      if (Pushes.SentFor(gameId).Contains(version))
        return;
      try
      {
        await attempted;
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        Pushes.SentFor(gameId).Should().Contain(version, $"the view at v{version} is pushed within {ChaosHold.Patience.TotalSeconds:0}s");
        return;
      }
    }
  }

  /// <summary>Seeds game <see cref="Seeded"/> with four people's seats carrying tokens, and opens each seat's page.</summary>
  private async Task<ChaosPlayer[]> SeatEveryoneAsync(object[] events)
  {
    string[] tokens = [SeatToken.New(), SeatToken.New(), SeatToken.New(), SeatToken.New()];
    await Host.SeedGameAsync(Seeded, events.Select(e => e is V1.PlayerJoined j
      ? new V2.PlayerJoinedV2(j.PlayerId, j.Name, j.Team, j.Seat, SeatToken.Hash(tokens[j.Seat.Number]))
      : e));

    var joins = events.OfType<V1.PlayerJoined>().ToArray();
    var players = joins.Select(j => Player(j.Name)).ToArray();
    await TrackAsync(async () =>
    {
      foreach (var (player, join) in players.Zip(joins))
        await player.TakeSeatAsync(Seeded, join.PlayerId.Value, tokens[join.Seat.Number]);
    });
    await ConvergeAsync(Seeded, players);
    return players;
  }

  /// <summary>Everyone moves as their page allows until one card is left in the hand; returns the player who holds it.</summary>
  private async Task<ChaosPlayer> PlayToTheLastCardAsync(ChaosPlayer[] players)
  {
    for (var moves = 0; moves < 100; moves++)
    {
      await ConvergeAsync(Seeded, players);
      var mover = players.Single(p => p.HasLegalMove);
      if (mover.View is { Stage: GameStage.Playing } view && view.Game.Players.Sum(p => p.Cards) == 1)
        return mover;
      await mover.MoveAsync();
    }

    throw new InvalidOperationException($"The hand did not reach its last card: {await LedgerAsync(Seeded)}");
  }
}
