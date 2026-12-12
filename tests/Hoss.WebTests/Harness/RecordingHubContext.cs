using Hoss.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace Hoss.WebTests.Harness;

/// <summary>
/// Stands in for SignalR's <see cref="IHubContext{GameHub}"/> so a test can see what was pushed to which
/// group without a real client connection (that would need the SignalR client package).
/// </summary>
public sealed class RecordingHubContext : IHubContext<GameHub>
{
  private readonly List<Push> _pushes = [];

  public record Push(string Group, string Method, object?[] Args);

  public IReadOnlyList<Push> Pushes
  {
    get { lock (_pushes) return [.. _pushes]; }
  }

  public void Clear()
  {
    lock (_pushes) _pushes.Clear();
  }

  public IHubClients Clients => new GroupsOnly(this);

  public IGroupManager Groups => throw new NotSupportedException();

  private sealed class GroupsOnly(RecordingHubContext owner) : IHubClients
  {
    public IClientProxy Group(string groupName) => new Proxy(owner, groupName);

    public IClientProxy All => throw new NotSupportedException();
    public IClientProxy AllExcept(IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
    public IClientProxy Client(string connectionId) => throw new NotSupportedException();
    public IClientProxy Clients(IReadOnlyList<string> connectionIds) => throw new NotSupportedException();
    public IClientProxy GroupExcept(string groupName, IReadOnlyList<string> excludedConnectionIds) => throw new NotSupportedException();
    public IClientProxy Groups(IReadOnlyList<string> groupNames) => throw new NotSupportedException();
    public IClientProxy User(string userId) => throw new NotSupportedException();
    public IClientProxy Users(IReadOnlyList<string> userIds) => throw new NotSupportedException();
  }

  private sealed class Proxy(RecordingHubContext owner, string group) : IClientProxy
  {
    public Task SendCoreAsync(string method, object?[] args, CancellationToken cancellationToken = default)
    {
      lock (owner._pushes) owner._pushes.Add(new Push(group, method, args));
      return Task.CompletedTask;
    }
  }
}
