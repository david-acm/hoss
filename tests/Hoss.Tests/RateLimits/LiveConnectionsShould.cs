using Hoss.RateLimits;

namespace Hoss.Tests.RateLimits;

/// <summary>
/// The live connections a client holds at once (docs/decisions/0012-rate-limits.md): counted while each connection's
/// transport request is open, a new one refused at its negotiate once the client holds the limit, the first refusal
/// marked for the log, and the count bounded in memory.
/// </summary>
public class LiveConnectionsShould
{
  private const string Ann = "203.0.113.7";
  private const string Bob = "198.51.100.20";
  private static readonly int Limit = RateLimitRules.LiveConnections.Count;

  private readonly LiveConnections _live = new();

  [Fact]
  public void Admit_a_client_below_the_limit()
  {
    Hold(Limit - 1, Ann);

    _live.Admit(Ann).IsAllowed.Should().BeTrue();
  }

  [Fact]
  public void Refuse_a_new_connection_once_the_client_holds_the_limit()
  {
    Hold(Limit, Ann);

    var verdict = _live.Admit(Ann);

    verdict.RefusedBy.Should().Be(RateLimitRules.LiveConnections);
    verdict.RetryAfter.Should().Be(TimeSpan.FromMinutes(1));
  }

  [Fact]
  public void Keep_counting_each_client_on_its_own()
  {
    Hold(Limit, Ann);

    _live.Admit(Bob).IsAllowed.Should().BeTrue();
  }

  [Fact]
  public void Admit_the_client_again_once_a_connection_closes()
  {
    var held = Hold(Limit, Ann);

    held[0].Dispose();

    _live.Admit(Ann).IsAllowed.Should().BeTrue();
    _live.OpenBy(Ann).Should().Be(Limit - 1);
  }

  [Fact]
  public void Count_a_closed_connection_once()
  {
    var held = Hold(2, Ann);

    held[0].Dispose();
    held[0].Dispose();

    _live.OpenBy(Ann).Should().Be(1);
  }

  [Fact]
  public void Mark_only_the_first_refusal_while_the_client_stays_at_the_limit()
  {
    Hold(Limit, Ann);

    Enumerable.Range(0, 3).Select(_ => _live.Admit(Ann).FirstRefusal).Should().Equal(true, false, false);
  }

  [Fact]
  public void Mark_the_first_refusal_again_once_the_client_dropped_below_the_limit()
  {
    var held = Hold(Limit, Ann);
    _live.Admit(Ann);
    held[0].Dispose();
    Hold(1, Ann);

    _live.Admit(Ann).FirstRefusal.Should().BeTrue();
  }

  [Fact]
  public void Forget_a_client_with_nothing_open()
  {
    Hold(1, Ann)[0].Dispose();

    _live.Clients.Should().Be(0);
  }

  [Fact]
  public void Leave_a_new_client_uncounted_once_it_holds_the_most_clients()
  {
    for (var client = 0; client < LiveConnections.MaxClients; client++)
      _live.Open($"client-{client}");

    Hold(Limit + 1, Ann);

    _live.Admit(Ann).IsAllowed.Should().BeTrue("a client past the cap is not counted");
  }

  [Fact]
  public void Forget_every_count_when_cleared()
  {
    Hold(Limit, Ann);

    _live.Clear();

    _live.Admit(Ann).IsAllowed.Should().BeTrue();
  }

  private List<IDisposable> Hold(int count, string client) =>
    Enumerable.Range(0, count).Select(_ => _live.Open(client)).ToList();
}
