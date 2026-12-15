using System.Diagnostics;
using Hoss.UiTests.Harness;

namespace Hoss.UiTests;

/// <summary>
/// A <c>GameChanged</c> push carries the move's W3C <c>traceparent</c> (docs/telemetry.md): the page's re-read runs under
/// it, so every screen's re-read joins the trace of the move that caused it. A push without one changes nothing.
/// </summary>
public sealed class GameChangedTraceShould
{
  private const string Move = "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01";

  [Fact]
  public async Task Run_the_re_read_inside_the_moves_trace()
  {
    var hub = new FakeHub();
    string? seen = null;
    hub.GameChanged += () =>
    {
      seen = Activity.Current?.TraceId.ToHexString();
      return Task.CompletedTask;
    };

    await hub.PushGameChangedAsync(Move);

    seen.Should().Be("0af7651916cd43dd8448eb211c80319c");
  }

  [Fact]
  public async Task Leave_the_trace_as_it_was_after_the_push()
  {
    var hub = new FakeHub();
    var before = Activity.Current;

    await hub.PushGameChangedAsync(Move);

    Activity.Current.Should().BeSameAs(before);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("not a traceparent")]
  public async Task Start_no_trace_for_a_push_without_one(string? traceParent)
  {
    var hub = new FakeHub();
    Activity? seen = new("unset");
    hub.GameChanged += () =>
    {
      seen = Activity.Current;
      return Task.CompletedTask;
    };

    await hub.PushGameChangedAsync(traceParent);

    seen.Should().BeNull();
  }
}
