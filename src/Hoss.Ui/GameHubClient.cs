using Hoss.Features.GetGame;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http.Connections.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace Hoss.Ui;

/// <summary>
/// The realtime contract (<c>Hoss.Realtime.GameHub</c>), in one place: connect to <c>/hubs/game</c>, call
/// <c>JoinGame(gameId)</c>, and raise <see cref="GameChanged"/> on each <c>GameChanged</c> push. The push
/// carries the public view (no cards); the page re-reads the game as its player to get their own view.
/// If the hub can't be reached the UI still refreshes after its own commands.
/// Methods are virtual so component tests can stand in for the socket.
/// </summary>
public class GameHubClient(NavigationManager navigation, ILogger<GameHubClient> logger) : IAsyncDisposable
{
  public const string HubPath = "hubs/game";

  private HubConnection? _connection;

  public event Func<Task>? GameChanged;

  public virtual async Task ConnectAsync(int gameId, CancellationToken ct = default)
  {
    await DisconnectAsync();

    var connection = new HubConnectionBuilder()
      .WithUrl(navigation.ToAbsoluteUri(HubPath), ConfigureConnection)
      .WithAutomaticReconnect()
      .Build();

    connection.On<GameResponse>("GameChanged", _ => RaiseGameChangedAsync());
    // A reconnect is a new connection: rejoin the group, then catch up on anything missed meanwhile.
    connection.Reconnected += async _ =>
    {
      await connection.InvokeAsync("JoinGame", gameId);
      await RaiseGameChangedAsync();
    };

    try
    {
      await connection.StartAsync(ct);
      await connection.InvokeAsync("JoinGame", gameId, ct);
      _connection = connection;
    }
    catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException)
    {
      logger.LogInformation("No live updates for game {GameId}: {Reason}", gameId, ex.Message);
      await connection.DisposeAsync();
    }
  }

  /// <summary>
  /// The transport options of the connection <see cref="ConnectAsync"/> opens. The app leaves SignalR's defaults; a
  /// test host that serves the hub in memory (no sockets) overrides this to hand SignalR its handler.
  /// </summary>
  protected virtual void ConfigureConnection(HttpConnectionOptions options)
  {
  }

  protected Task RaiseGameChangedAsync() => GameChanged?.Invoke() ?? Task.CompletedTask;

  public virtual async ValueTask DisposeAsync()
  {
    await DisconnectAsync();
    GC.SuppressFinalize(this);
  }

  /// <summary>Leave the game's live updates (the page is going away).</summary>
  public virtual async Task DisconnectAsync()
  {
    if (_connection is null)
      return;
    await _connection.DisposeAsync();
    _connection = null;
  }
}
