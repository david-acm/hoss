namespace Hoss.Ui;

/// <summary>Stub for the red commit of #332: the connection status the player is shown up front.</summary>
public enum ConnectionNotice
{
  None,
  Offline,
  Trying,
  Reconnecting,
}

/// <summary>Stub for the red commit of #332.</summary>
public sealed class ConnectionStatus
{
  public ConnectionNotice Notice => ConnectionNotice.None;

  public event Action? Changed { add { } remove { } }

  public void BrowserOnline(bool online) { }

  public Task CheckAsync(CancellationToken ct = default) => Task.CompletedTask;
}
