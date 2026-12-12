using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;

namespace Hoss.Ui;

public class GameHubClient(NavigationManager navigation, ILogger<GameHubClient> logger)
{
  public NavigationManager Navigation => navigation;

  public ILogger Logger => logger;

  public virtual Task ConnectAsync(int gameId, int? playerId, CancellationToken ct = default) => throw new NotImplementedException();

  public virtual Task DisconnectAsync() => throw new NotImplementedException();

  protected Task RaiseGameChangedAsync() => throw new NotImplementedException();
}
