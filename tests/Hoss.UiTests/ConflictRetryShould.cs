using Hoss.Features.ReadyUp;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// How <see cref="GameSession"/> answers a command that lost a race with another command on the same game (409: nothing
/// was written), #95: it quietly re-reads and sends again, after a short random pause, up to five more times within about
/// two seconds; only then does it ask the player to try again. Timed on a <see cref="FakeClock"/>, so it is deterministic.
/// </summary>
public sealed class ConflictRetryShould
{
  private const int Code = 4242;
  private const string Again = "Someone else moved at the same moment. Try again.";
  private static readonly string Ready = $"/api/games/{Code}/players/1/ready";

  private readonly FakeApi _api = new() { Game = new(Code, [new(1, "Alice", Hoss.Domain.Team.NorthSouth, 0, false, 0)], false, []) };
  private readonly FakeClock _clock = new();

  private int Posts => _api.Requests.Count(r => r.Method == HttpMethod.Post);

  [Fact]
  public async Task Send_a_collided_command_up_to_five_more_times_without_a_word()
  {
    _api.Conflict(HttpMethod.Post, Ready, times: 5);
    _api.Reply(HttpMethod.Post, Ready, new ReadyUpResponse(Code, 1, false));
    var session = await SessionAsync();

    await RunAsync(session.ReadyAsync(), step: TimeSpan.FromMilliseconds(250));

    session.Error.Should().BeNull();
    Posts.Should().Be(6, "the first send and five retries");
  }

  [Fact]
  public async Task Ask_to_try_again_after_five_retries()
  {
    _api.Conflict(HttpMethod.Post, Ready, times: 100);
    var session = await SessionAsync();

    await RunAsync(session.ReadyAsync(), step: TimeSpan.FromMilliseconds(250));

    session.Error.Should().Be(Again);
    Posts.Should().Be(6);
  }

  [Fact]
  public async Task Ask_to_try_again_once_about_two_seconds_have_passed()
  {
    _api.Conflict(HttpMethod.Post, Ready, times: 100);
    var session = await SessionAsync();

    await RunAsync(session.ReadyAsync(), step: TimeSpan.FromSeconds(1));   // every pause takes a second here

    session.Error.Should().Be(Again);
    Posts.Should().Be(3, "sent at 0 s, 1 s and 2 s; no retry starts after two seconds");
  }

  [Fact]
  public async Task Pause_before_each_retry()
  {
    _api.Conflict(HttpMethod.Post, Ready);
    var session = await SessionAsync();

    var ready = session.ReadyAsync();
    await WaitUntilAsync(() => _clock.Waiting);

    Posts.Should().Be(1, "the retry waits for its pause");
    _clock.Advance(TimeSpan.FromMilliseconds(250));
    await ready.WaitAsync(TimeSpan.FromSeconds(5));
    Posts.Should().Be(2);
  }

  private async Task<GameSession> SessionAsync()
  {
    var session = new GameSession(new VisitClient(new HttpClient(_api) { BaseAddress = new Uri("http://localhost/") }), _clock);
    await session.LoadAsync(Code, playerId: 1);
    return session;
  }

  /// <summary>Lets <paramref name="command"/> run, moving the clock by <paramref name="step"/> whenever it pauses.</summary>
  private async Task RunAsync(Task command, TimeSpan step)
  {
    while (!command.IsCompleted)
    {
      await WaitUntilAsync(() => command.IsCompleted || _clock.Waiting);
      if (_clock.Waiting)
        _clock.Advance(step);
    }

    await command;
  }

  private static async Task WaitUntilAsync(Func<bool> condition)
  {
    using var window = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    while (!condition())
      await Task.Delay(TimeSpan.FromMilliseconds(1), window.Token);
  }
}
