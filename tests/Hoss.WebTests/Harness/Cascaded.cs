using Hoss.Features;
using Wolverine.Tracking;

namespace Hoss.WebTests.Harness;

public static class Cascaded
{
  /// <summary>
  /// The one <see cref="GameChanged"/> a request cascaded. Two handlers take it (the realtime push and the
  /// bot driver) and Wolverine 7 gives each handler its own envelope, so it is executed once per handler:
  /// exactly once each, and always the same message.
  /// </summary>
  public static GameChanged SingleGameChanged(this ITrackedSession tracked)
  {
    var envelopes = tracked.Executed.Envelopes().Where(e => e.Message is GameChanged).ToList();
    envelopes.GroupBy(e => e.Destination).Should().OnlyContain(handler => handler.Count() == 1, "each handler gets the message once");
    return envelopes.Select(e => (GameChanged)e.Message!).Distinct().Should().ContainSingle().Subject;
  }
}
