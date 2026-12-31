using Hoss.Tests.Features.LeaveGame;
using Hoss.Tests.Telemetry;
using Microsoft.Extensions.Logging;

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
  private bool _readsFail, _sendsFail;
  private int _reads;

  public LostGameMessagesShould() =>
    _messages = new LostGameMessages(_clock, (_, _) =>
    {
      _reads++;
      return _readsFail ? Task.FromException<long?>(new TimeoutException("The database is out")) : Task.FromResult(_version);
    }, game =>
    {
      if (_sendsFail)
        return Task.FromException(new TimeoutException("The database is out"));
      _sent.Add(game);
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
  public void Keep_trying_for_as_long_as_the_database_is_out()
  {
    _readsFail = true;
    _messages.Lost(Game);
    Pass(times: 200);
    _sent.Should().BeEmpty();
    _reads.Should().Be(200, "one read at a time, the longest wait apart");
    Lines(LogLevel.Warning).Should().Be(1, "a long outage does not fill the log");

    _readsFail = false;
    _sendsFail = true;   // it answers a read, but not yet a write
    Pass(times: 1);
    _sent.Should().BeEmpty();

    _sendsFail = false;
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

    for (var times = 2; times < LostGameMessages.MostResends; times++)
      LoseAndSend();
    _sent.Should().HaveCount(LostGameMessages.MostResends);
    Lines(LogLevel.Error).Should().Be(0);

    LoseAndSend();
    _sent.Should().HaveCount(LostGameMessages.MostResends, "it can never be handled");
    Lines(LogLevel.Error).Should().Be(1);
  }

  [Fact]
  public void Start_over_once_the_table_has_moved_on()
  {
    for (var times = 0; times <= LostGameMessages.MostResends; times++)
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

  private int Lines(LogLevel level) => _log.Entries.Count(e => e.Level == level);
}
