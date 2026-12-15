using System.Threading.Channels;
using Hoss.Domain;
using Hoss.Features.QuickReactions;
using Hoss.Realtime;
using Hoss.WebTests.Harness;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace Hoss.WebTests.Realtime;

/// <summary>
/// Quick reactions through the real hub, on real SignalR connections to the test host: a seated person's reaction reaches
/// every connection in the game's group; without the seat's token, with an id outside the fixed set, or sooner than three
/// seconds after the seat's last one, it reaches nobody. Nothing is ever stored.
/// </summary>
public class QuickReactionsShould(AppFixture fixture) : IntegrationTest(fixture)
{
  [Fact]
  public async Task Send_a_seated_persons_reaction_to_everyone_at_the_table()
  {
    var (gameId, ann, bob) = await TwoPeopleAsync();
    await using var annScreen = await ListenAsync(gameId);
    await using var bobScreen = await ListenAsync(gameId);

    var outcome = await annScreen.ReactAsync(gameId, ann.PlayerId, ann.SeatToken, QuickReactions.Nice);

    outcome.Should().Be(ReactOutcome.Sent);
    (await bobScreen.NextAsync()).Should().Be(new ReactionSent(gameId, ann.Seat, QuickReactions.Nice));
    (await annScreen.NextAsync()).Should().Be(new ReactionSent(gameId, ann.Seat, QuickReactions.Nice), "the sender sees their own bubble too");
  }

  [Fact]
  public async Task Refuse_a_reaction_without_the_seats_token()
  {
    var (gameId, ann, bob) = await TwoPeopleAsync();
    await using var screen = await ListenAsync(gameId);

    (await screen.ReactAsync(gameId, ann.PlayerId, null, QuickReactions.Nice)).Should().Be(ReactOutcome.SeatTokenRequired);
    (await screen.ReactAsync(gameId, ann.PlayerId, bob.SeatToken, QuickReactions.Nice)).Should().Be(ReactOutcome.SeatTokenRequired,
      "Bob's token is not Ann's");

    await screen.ReactAsync(gameId, bob.PlayerId, bob.SeatToken, QuickReactions.Oops);
    (await screen.NextAsync()).Seat.Should().Be(bob.Seat, "the refused ones were never sent");
  }

  [Fact]
  public async Task Refuse_a_reaction_outside_the_fixed_set()
  {
    var (gameId, ann, _) = await TwoPeopleAsync();
    await using var screen = await ListenAsync(gameId);

    (await screen.ReactAsync(gameId, ann.PlayerId, ann.SeatToken, "you're terrible")).Should().Be(ReactOutcome.UnknownReaction);

    await screen.ReactAsync(gameId, ann.PlayerId, ann.SeatToken, QuickReactions.Eyes);
    (await screen.NextAsync()).Reaction.Should().Be(QuickReactions.Eyes, "the unknown one was never sent, and did not use up Ann's turn");
  }

  [Fact]
  public async Task Refuse_a_seat_that_is_not_a_person_at_the_table()
  {
    var (gameId, ann, _) = await TwoPeopleAsync();
    await using var screen = await ListenAsync(gameId);

    (await screen.ReactAsync(gameId, 9, ann.SeatToken, QuickReactions.Nice)).Should().Be(ReactOutcome.NotSeated);
    (await screen.ReactAsync(gameId + 1, ann.PlayerId, ann.SeatToken, QuickReactions.Nice)).Should().Be(ReactOutcome.NotSeated);
  }

  [Fact]
  public async Task Let_a_seat_react_once_every_three_seconds()
  {
    var (gameId, ann, bob) = await TwoPeopleAsync();
    await using var screen = await ListenAsync(gameId);

    (await screen.ReactAsync(gameId, ann.PlayerId, ann.SeatToken, QuickReactions.Nice)).Should().Be(ReactOutcome.Sent);
    (await screen.ReactAsync(gameId, ann.PlayerId, ann.SeatToken, QuickReactions.Party)).Should().Be(ReactOutcome.TooSoon);
    (await screen.ReactAsync(gameId, bob.PlayerId, bob.SeatToken, QuickReactions.Party)).Should().Be(ReactOutcome.Sent, "each seat has its own wait");

    (await screen.NextAsync()).Reaction.Should().Be(QuickReactions.Nice);
    (await screen.NextAsync()).Should().Be(new ReactionSent(gameId, bob.Seat, QuickReactions.Party), "Ann's second never went out");
  }

  [Fact]
  public async Task Store_nothing()
  {
    var (gameId, ann, _) = await TwoPeopleAsync();
    var events = await EventsOf(gameId);
    var version = (await SnapshotOf(gameId))!.Version;
    Hub.Clear();
    await using var screen = await ListenAsync(gameId);

    await screen.ReactAsync(gameId, ann.PlayerId, ann.SeatToken, QuickReactions.Nice);
    await screen.NextAsync();

    (await EventsOf(gameId)).Should().HaveCount(events.Count, "a reaction is never in the stream");
    (await SnapshotOf(gameId))!.Version.Should().Be(version);
    Hub.Pushes.Should().BeEmpty("no GameChanged either: nothing committed");
  }

  [Fact]
  public async Task Carry_the_bots_answer_with_the_reaction()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    await Host.AddBotAsync(gameId, ann.PlayerId, Team.NorthSouth, BotLevel.Easy);
    await Host.AddBotAsync(gameId, ann.PlayerId, Team.EastWest, BotLevel.Easy);
    var game = (await SnapshotOf(gameId))!;
    await using var screen = await ListenAsync(gameId);

    await screen.ReactAsync(gameId, ann.PlayerId, ann.SeatToken, QuickReactions.WellPlayed);

    (await screen.NextAsync()).Reply.Should().Be(BotReplies.For(game, new Seat(ann.Seat), QuickReactions.WellPlayed),
      "the answer the bots give at this moment, or none");
  }

  private async Task<(int GameId, Hoss.Features.JoinGame.JoinGameResponse Ann, Hoss.Features.JoinGame.JoinGameResponse Bob)> TwoPeopleAsync()
  {
    var gameId = await Host.CreateGameAsync();
    var ann = await Host.JoinAsync(gameId, "Ann", Team.NorthSouth);
    var bob = await Host.JoinAsync(gameId, "Bob", Team.EastWest);
    return (gameId, ann, bob);
  }

  private async Task<Screen> ListenAsync(int gameId)
  {
    var connection = new HubConnectionBuilder()
      .WithUrl(new Uri(Host.Server.BaseAddress, "hubs/game"), options =>
      {
        options.HttpMessageHandlerFactory = _ => Host.Server.CreateHandler();
        options.Transports = HttpTransportType.LongPolling;
      })
      .Build();
    var screen = new Screen(connection);
    await connection.StartAsync();
    await connection.InvokeAsync(nameof(GameHub.JoinGame), gameId);
    return screen;
  }

  /// <summary>One screen at the table: its connection, and the reactions it received, in order.</summary>
  private sealed class Screen : IAsyncDisposable
  {
    private readonly HubConnection _connection;
    private readonly Channel<ReactionSent> _received = Channel.CreateUnbounded<ReactionSent>();

    public Screen(HubConnection connection)
    {
      _connection = connection;
      connection.On<ReactionSent>(QuickReactions.ReactedMethod, sent => _received.Writer.TryWrite(sent));
    }

    public Task<ReactOutcome> ReactAsync(int gameId, int playerId, string? token, string reaction) =>
      _connection.InvokeAsync<ReactOutcome>(QuickReactions.ReactMethod, gameId, playerId, token, reaction);

    /// <summary>The next reaction this screen received (waits for it, within a bound).</summary>
    public async Task<ReactionSent> NextAsync() => await _received.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(10));

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
  }
}
