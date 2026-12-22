namespace Hoss.RateLimits;

/// <summary>
/// The live connections each client holds at once (<see cref="RateLimitRules.LiveConnections"/>), in memory, one app
/// copy (ADR 0006; a restart forgets them). A connection is counted while its transport request is open (a WebSocket or
/// an event stream stays open for the connection's life; a long poll is open most of it), and a client already holding
/// the limit is refused at the <c>negotiate</c> that would open another, before any transport is chosen, so a refusal
/// can't fall back to long polling and slip past. At most <see cref="MaxClients"/> clients are counted; past that a new
/// one isn't (the address-free rate limits still hold it).
/// </summary>
public sealed class LiveConnections
{
  /// <summary>The most clients counted at once.</summary>
  public const int MaxClients = 50_000;

  private readonly Lock _counting = new();
  private readonly Dictionary<string, Held> _held = [];

  /// <summary>How many clients hold a connection now.</summary>
  public int Clients
  {
    get
    {
      lock (_counting)
        return _held.Count;
    }
  }

  /// <summary>Whether <paramref name="client"/> may open one more; a refusal is marked first until it drops below the limit.</summary>
  public Verdict Admit(string client)
  {
    var limit = RateLimitRules.LiveConnections;
    lock (_counting)
    {
      if (!_held.TryGetValue(client, out var held) || held.Open < limit.Count)
        return Verdict.Allowed;

      var first = !held.Refused;
      held.Refused = true;
      return new Verdict(limit, limit.Window, first);
    }
  }

  /// <summary>Counts one open connection of <paramref name="client"/> until the returned handle is disposed (once).</summary>
  public IDisposable Open(string client)
  {
    lock (_counting)
    {
      if (!_held.TryGetValue(client, out var held))
      {
        if (_held.Count >= MaxClients)
          return Release.Nothing;
        _held[client] = held = new Held();
      }

      held.Open++;
      return new Release(this, client);
    }
  }

  /// <summary>How many connections <paramref name="client"/> holds now.</summary>
  public int OpenBy(string client)
  {
    lock (_counting)
      return _held.TryGetValue(client, out var held) ? held.Open : 0;
  }

  /// <summary>Forgets every count (tests).</summary>
  public void Clear()
  {
    lock (_counting)
      _held.Clear();
  }

  private void Close(string client)
  {
    lock (_counting)
    {
      if (!_held.TryGetValue(client, out var held))
        return;
      held.Open--;
      if (held.Open <= 0)
        _held.Remove(client);
      else if (held.Open < RateLimitRules.LiveConnections.Count)
        held.Refused = false;
    }
  }

  private sealed class Held
  {
    public int Open;
    public bool Refused;
  }

  private sealed class Release(LiveConnections? connections, string client) : IDisposable
  {
    public static Release Nothing { get; } = new(null, "");

    private int _released;

    public void Dispose()
    {
      if (connections is not null && Interlocked.Exchange(ref _released, 1) == 0)
        connections.Close(client);
    }
  }
}
