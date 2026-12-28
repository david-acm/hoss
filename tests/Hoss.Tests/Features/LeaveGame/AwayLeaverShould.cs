using Hoss.Domain;
using Hoss.Features.LeaveGame;
using Hoss.Telemetry;
using Hoss.Tests.Telemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hoss.Tests.Features.LeaveGame;

/// <summary>What becomes of a leaving that can't be stored (docs/away.md); the ones that can are the integration tests' (<c>AwayShould</c>).</summary>
public class AwayLeaverShould
{
  private readonly RecordingLogger<AwayLeaver> _log = new();

  [Fact]
  public async Task Give_up_with_an_error_after_a_few_tries_while_the_store_stays_down()
  {
    using var turns = new TurnMetrics(TimeProvider.System);
    var store = new Down();

    var end = await new AwayLeaver(store, turns, _log).LeaveAsync(4242, new PlayerId(1), CancellationToken.None);

    end.Should().Be(AwayEnd.Over, "the count is over; the seat stays taken");
    store.Asked.Should().Be(4);
    _log.Entries.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Error);
    _log.Entries[0].Properties["GameId"].Should().Be(4242);
  }

  [Fact]
  public async Task Leave_the_tap_to_a_returning_player_while_the_store_stays_down()
  {
    using var turns = new TurnMetrics(TimeProvider.System);

    await new AwayLeaver(new Down(), turns, _log).ComeBackAsync(4242, new PlayerId(1), CancellationToken.None);

    _log.Entries.Should().ContainSingle().Which.Properties["Outcome"].Should().Be("back");
  }

  [Fact]
  public async Task Stop_quietly_with_the_host()
  {
    using var turns = new TurnMetrics(TimeProvider.System);

    var end = await new AwayLeaver(new Down(), turns, _log).LeaveAsync(4242, new PlayerId(1), new CancellationToken(canceled: true));

    end.Should().Be(AwayEnd.Over);
    _log.Entries.Should().BeEmpty("nothing failed");
  }

  private sealed class Down : IServiceScopeFactory
  {
    public int Asked { get; private set; }

    public IServiceScope CreateScope()
    {
      Asked++;
      throw new InvalidOperationException("no database");
    }
  }
}
