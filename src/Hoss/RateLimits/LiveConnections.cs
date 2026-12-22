namespace Hoss.RateLimits;

public sealed class LiveConnections
{
  public const int MaxClients = 50_000;

  public int Clients => throw new NotImplementedException();

  public Verdict Admit(string client) => throw new NotImplementedException();

  public IDisposable Open(string client) => throw new NotImplementedException();

  public int OpenBy(string client) => throw new NotImplementedException();

  public void Clear() => throw new NotImplementedException();
}
