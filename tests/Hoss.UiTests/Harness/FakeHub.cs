using Hoss.Ui;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hoss.UiTests.Harness;

/// <summary>The hub client without a socket: records connections and lets a test push <c>GameChanged</c>.</summary>
public sealed class FakeHub() : GameHubClient(null!, NullLogger<GameHubClient>.Instance)
{
  public List<int> Connections { get; } = [];

  public bool Disconnected { get; private set; }

  public override Task ConnectAsync(int gameId, CancellationToken ct = default)
  {
    Connections.Add(gameId);
    return Task.CompletedTask;
  }

  public override Task DisconnectAsync()
  {
    Disconnected = true;
    return Task.CompletedTask;
  }

  public Task PushGameChangedAsync() => RaiseGameChangedAsync();
}
