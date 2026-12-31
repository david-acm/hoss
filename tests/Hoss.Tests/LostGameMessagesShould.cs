using System.Data.Common;
using Hoss.Domain;
using Hoss.Features;
using Hoss.Features.Bots;
using Hoss.Tests.Features.LeaveGame;
using Hoss.Tests.Telemetry;
using Microsoft.Extensions.Logging;
using Wolverine;

namespace Hoss.Tests;

/// <summary>
/// When a game that lost a message is read and sent its change again: at once enough for a table to go on, for as long as the
/// database is out, and not forever for a message that can never be handled. That a bot then moves is the chaos experiments'
/// (<c>BotTableStallShould</c>).
/// </summary>
public class LostGameMessagesShould
{
  private const int Game = 4242, Other = 4343;
  private static readonly TimeSpan Long = LostGameMessages.LongestWait;

  private readonly AwaySeatsShould.SteppedClock _clock = new();
  private readonly RecordingLogger<LostGameMessages> _log = new();
  private readonly CancellationTokenSource _stopping = new();
  private readonly List<int> _sent = [];
  private readonly LostGameMessages _messages;
  private long? _version = 7;
  private Exception? _readFails, _sendFails;
  private Action _asItIsSent = () => { };
  private int _reads;

  public LostGameMessagesShould() =>
    _messages = new LostGameMessages(_clock, (_, _) =>
    {
      _reads++;
      return _readFails is { } fault ? Task.FromException<long?>(fault) : Task.FromResult(_version);
    }, game =>
    {
      if (_sendFails is { } fault)
        return Task.FromException(fault);
      _sent.Add(game);
      _asItIsSent();
      return Task.CompletedTask;
    }, _log, _stopping.Token);

  [Fact]
  public void Send_a_lost_change_again_once_after_a_short_wait()
  {
    _messages.Lost(Game);
    _sent.Should().BeEmpty("the database has only just failed it");

    _clock.Advance(LostGameMessages.FirstWait);
    _sent.Should().Equal(Game);

    Pass(times: 10);
    _sent.Should().ContainSingle("nothing was lost since");
    _reads.Should().Be(1, "a game that lost nothing is not read");
  }

  [Fact]
  public void Answer_the_messages_one_change_lost_once_and_each_game_by_itself()
  {
    _messages.Lost(Game);   // the push's
    _messages.Lost(Other);
    _messages.Lost(Game);   // the bot driver's

    _clock.Advance(LostGameMessages.FirstWait);

    _sent.Should().Equal(Game, Other);
  }

  [Fact]
  public void Answer_a_change_lost_again_while_it_is_being_sent()
  {
    _asItIsSent = () =>
    {
      _asItIsSent = () => { };
      _messages.Lost(Game);
    };

    LoseAndSend();
    Pass(times: 10);

    _sent.Should().Equal(Game, Game);
  }

  [Theory]
  [InlineData("refused")]
  [InlineData("refused, wrapped")]
  [InlineData("no answer in time")]
  [InlineData("cancelled")]
  public void Keep_trying_for_as_long_as_the_database_is_out(string how)
  {
    Exception outage = how switch
    {
      "refused" => new Refused(),
      "refused, wrapped" => new InvalidOperationException("The store's own", new Refused()),
      "no answer in time" => new TimeoutException(),
      _ => new TaskCanceledException(),
    };
    _readFails = outage;
    _messages.Lost(Game);
    Pass(times: 200);
    _sent.Should().BeEmpty();
    _reads.Should().Be(200, "one read at a time, the longest wait apart");
    Lines(LogLevel.Warning).Should().Be(1, "a long outage does not fill the log");

    _readFails = null;
    _sendFails = outage;   // it answers a read, but not yet a write
    Pass(times: 1);
    _sent.Should().BeEmpty();

    _sendFails = null;
    Pass(times: 1);
    _sent.Should().Equal(Game);
    Lines(LogLevel.Error).Should().Be(0);
  }

  [Fact]
  public void Wait_longer_each_time_the_same_change_is_lost_and_give_it_up_in_the_end()
  {
    LoseAndSend();
    _messages.Lost(Game);
    _clock.Advance(LostGameMessages.FirstWait);
    _sent.Should().ContainSingle("lost again at the same version, it waits longer");
    _clock.Advance(LostGameMessages.FirstWait * 2);
    _sent.Should().HaveCount(2);

    for (var times = 2; times < LostGameMessages.MostTries; times++)
      LoseAndSend();
    _sent.Should().HaveCount(LostGameMessages.MostTries);
    Lines(LogLevel.Error).Should().Be(0);

    LoseAndSend();
    _sent.Should().HaveCount(LostGameMessages.MostTries, "it can never be handled");
    Lines(LogLevel.Error).Should().Be(1);
  }

  [Fact]
  public void Give_up_a_game_that_cannot_be_read_when_the_database_is_not_to_blame()
  {
    _readFails = new FormatException("A damaged snapshot");
    _messages.Lost(Game);

    Pass(times: 100);

    _reads.Should().Be(LostGameMessages.MostTries);
    _sent.Should().BeEmpty();
    Lines(LogLevel.Error).Should().Be(1);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task Hear_of_every_game_message_that_is_given_up(bool turn)
  {
    var log = new RecordingLogger<GameMessageRetries>();
    var failure = new TaskCanceledException();

    var stored = await new GivenUpGameMessages(_messages, log)
      .BeforeStoreAsync(new Envelope(turn ? new BotTurn(Game, new Seat(1), 7) : new GameChanged(Game)), failure, CancellationToken.None);

    stored.Should().BeSameAs(failure, "the dead letter keeps its reason");
    var line = log.Entries.Should().ContainSingle().Which;
    line.Level.Should().Be(LogLevel.Error);
    line.Properties["GameId"].Should().Be(Game);
    line.Properties["MessageType"].Should().Be(turn ? nameof(BotTurn) : nameof(GameChanged));
    Pass(times: 1);
    _sent.Should().Equal(Game);
  }

  [Fact]
  public async Task Leave_other_messages_alone()
  {
    var log = new RecordingLogger<GameMessageRetries>();

    await new GivenUpGameMessages(_messages, log).BeforeStoreAsync(new Envelope("another message"), null, CancellationToken.None);

    Pass(times: 1);
    log.Entries.Should().BeEmpty();
    _reads.Should().Be(0);
  }

  [Fact]
  public void Start_over_once_the_table_has_moved_on()
  {
    for (var times = 0; times <= LostGameMessages.MostTries; times++)
      LoseAndSend();
    _sent.Clear();

    _version++;
    _messages.Lost(Game);
    _clock.Advance(LostGameMessages.FirstWait);

    _sent.Should().Equal(Game);
  }

  [Fact]
  public void Send_nothing_for_a_game_that_is_gone()
  {
    _version = null;
    _messages.Lost(Game);

    Pass(times: 10);

    _sent.Should().BeEmpty();
    _reads.Should().Be(1);
  }

  [Fact]
  public void Send_nothing_once_the_host_stops()
  {
    _messages.Lost(Game);
    _stopping.Cancel();
    _messages.Lost(Other);

    Pass(times: 10);

    _sent.Should().BeEmpty("the next start sends every due bot's turn");
    _reads.Should().Be(0);
  }

  private void LoseAndSend()
  {
    _messages.Lost(Game);
    Pass(times: 2);   // the first wait, then the one that grows with every loss
  }

  /// <summary>Lets the longest wait pass, <paramref name="times"/> times.</summary>
  private void Pass(int times)
  {
    for (var i = 0; i < times; i++)
      _clock.Advance(Long);
  }

  /// <summary>What a database that refuses throws (SqlException has no public constructor).</summary>
  private sealed class Refused() : DbException("The database is out");

  private int Lines(LogLevel level) => _log.Entries.Count(e => e.Level == level);
}
