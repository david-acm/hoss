using System.Collections.Concurrent;
using System.Net;
using Hoss.Realtime;
using Hoss.Web;
using Hoss.WebTests.Harness;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hoss.WebTests.Sleep;

/// <summary>
/// The server stays up for a quiet table (docs/deploy.md): Azure counts requests before it puts the app to sleep, and a page
/// that waits in a lobby makes none, so the server makes one to its own public address while a player looks at a table.
/// No host and no database: the service alone, with a clock the test moves.
/// </summary>
public sealed class StayAwakeShould : IAsyncLifetime
{
  private const string Address = "https://hoss.example.test/";
  private const string Phone = "phone";

  private readonly FakeClock _clock = new();
  private readonly Asked _asked = new();
  private readonly OpenPages _pages = new();
  private StayAwake? _service;

  public Task InitializeAsync() => Task.CompletedTask;

  public async Task DisposeAsync()
  {
    if (_service is null)
      return;
    await _service.StopAsync(CancellationToken.None);
    _service.Dispose();
  }

  [Fact]
  public async Task Ask_its_own_public_address_while_a_player_waits_in_a_quiet_lobby()
  {
    await StartAsync(Address);
    _pages.Opened(Phone);

    await PassAsync(asks: 1);
    await PassAsync(asks: 2);

    _asked.Addresses.Should().OnlyContain(a => a == new Uri("https://hoss.example.test/health/live"),
      "the request goes in from outside, where Azure counts it, and wakes no database");
  }

  [Fact]
  public async Task Let_the_server_sleep_once_nobody_is_at_a_table()
  {
    await StartAsync(Address);
    _pages.Opened(Phone);
    await PassAsync(asks: 1);

    _pages.Closed(Phone);

    await PassAsync(asks: 1);
    await PassAsync(asks: 1);
  }

  [Fact]
  public async Task Go_on_asking_after_a_request_that_failed()
  {
    await StartAsync(Address);
    _pages.Opened(Phone);
    _asked.Fail = true;
    await PassAsync(asks: 1);

    _asked.Fail = false;

    await PassAsync(asks: 2);
  }

  /// <summary>Nothing puts a local server or a test's to sleep.</summary>
  [Fact]
  public async Task Ask_nothing_where_no_address_is_configured()
  {
    await StartAsync(address: null);
    _pages.Opened(Phone);

    await _service!.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));   // it is done, not waiting for the next time to ask

    _asked.Addresses.Should().BeEmpty();
  }

  /// <summary>A setting that is no web address costs the sleep, not the server: this service failing would stop it.</summary>
  [Theory]
  [InlineData("hoss.example.test")]
  [InlineData("ftp://hoss.example.test/")]
  public async Task Leave_the_server_running_with_an_address_it_cannot_ask(string address)
  {
    await StartAsync(address);

    await _service!.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5));

    _asked.Addresses.Should().BeEmpty();
  }

  /// <summary>One is lost, or late, and the server is still up: the shortest sleep setting is dev's 5 minutes.</summary>
  [Fact]
  public void Ask_well_inside_the_shortest_sleep_setting() =>
    (StayAwake.Every * 2).Should().BeLessThan(TimeSpan.FromMinutes(5));

  private async Task StartAsync(string? address)
  {
    var configuration = new ConfigurationBuilder()
      .AddInMemoryCollection(new Dictionary<string, string?> { [HostApiAddress.Setting] = address }).Build();
    _service = new StayAwake(_pages, configuration, _asked, _clock, NullLogger<StayAwake>.Instance);
    await _service.StartAsync(CancellationToken.None);
  }

  /// <summary>One wait goes by; <paramref name="asks"/> requests have been made in all by the time the next one starts.</summary>
  private async Task PassAsync(int asks)
  {
    await WaitingAsync();
    _clock.Advance(StayAwake.Every);
    await WaitingAsync();
    _asked.Addresses.Should().HaveCount(asks);
  }

  private async Task WaitingAsync()
  {
    using var giveUp = new CancellationTokenSource(TimeSpan.FromSeconds(5));
    while (!_clock.Waiting)
      await Task.Delay(TimeSpan.FromMilliseconds(5), giveUp.Token);
  }

  private sealed class Asked : HttpMessageHandler
  {
    public ConcurrentQueue<Uri?> Addresses { get; } = [];

    public bool Fail { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
      Addresses.Enqueue(request.RequestUri);
      return Fail ? throw new HttpRequestException("no way through") : Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
    }
  }
}
