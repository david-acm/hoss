using System.Net;
using Hoss.Features.GetFeatures;
using Hoss.Ui;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>Every call the page makes counts as waiting until it is answered, or fails.</summary>
public sealed class WaitingCallsShould : IDisposable
{
  private readonly FakeClock _clock = new();
  private readonly FeatureFlags _flags = new();
  private readonly ConnectionStatus _status;
  private readonly TaskCompletionSource<HttpResponseMessage> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
  private readonly HttpClient _http;

  public WaitingCallsShould()
  {
    _flags.Set(new Dictionary<string, bool> { [HossFeatures.WaitingMessages] = true });
    var server = new Server(_answer.Task);
    _status = new ConnectionStatus(server, new ApiAddress(new Uri("http://localhost/")), _clock);
    _http = new HttpClient(new WaitingCalls(_status, _flags, server)) { BaseAddress = new Uri("http://localhost/") };
  }

  public void Dispose()
  {
    _http.Dispose();
    _status.Dispose();
  }

  [Fact]
  public async Task Say_the_server_is_slow_until_the_call_is_answered()
  {
    var call = _http.GetAsync("api/games/1");
    _clock.Advance(ConnectionStatus.SlowAfter);
    _status.Notice.Should().Be(ConnectionNotice.Trying);

    using var ok = new HttpResponseMessage(HttpStatusCode.OK);
    _answer.SetResult(ok);
    await call;

    _status.Notice.Should().Be(ConnectionNotice.None);
  }

  [Fact]
  public async Task Say_nothing_of_a_slow_call_with_the_waiting_messages_off()
  {
    _flags.Set(new Dictionary<string, bool> { [HossFeatures.WaitingMessages] = false });
    var call = _http.GetAsync("api/games/1");
    _clock.Advance(ConnectionStatus.SlowAfter);

    _status.Notice.Should().Be(ConnectionNotice.None, "as before the messages");

    using var ok = new HttpResponseMessage(HttpStatusCode.OK);
    _answer.SetResult(ok);
    await call;
  }

  [Fact]
  public async Task Say_nothing_more_of_a_call_that_failed()
  {
    var call = _http.GetAsync("api/games/1");
    _clock.Advance(ConnectionStatus.SlowAfter);

    _answer.SetException(new HttpRequestException("gone"));
    await FluentActions.Awaiting(() => call).Should().ThrowAsync<HttpRequestException>();

    _status.Notice.Should().Be(ConnectionNotice.None);
  }

  private sealed class Server(Task<HttpResponseMessage> answer) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => answer;
  }
}
