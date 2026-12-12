using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Logging;

namespace Hoss.Ui;

/// <summary>
/// The realtime contract, in one place: connect to <c>/hubs/game</c>, call <c>JoinGame(gameId, playerId?)</c>,
/// and raise <see cref="GameChanged"/> on each <c>GameChanged</c> push (the page then re-reads the game).
/// Until the hub exists the connection simply fails and the UI refreshes after its own commands only.
/// Methods are virtual so component tests can stand in for the socket.
/// </summary>
public class GameHubClient(NavigationManager navigation, ILogger<GameHubClient> logger) : IAsyncDisposable
{
  public const string HubPath = "hubs/game";

  private HubConnection? _connection;

  public event Func<Task>? GameChanged;

  public virtual async Task ConnectAsync(int gameId, int? playerId, CancellationToken ct = default)
  {
    await DisconnectAsync();

    var connection = new HubConnectionBuilder()
      .WithUrl(navigation.ToAbsoluteUri(HubPath))
      .WithAutomaticReconnect()
      .Build();

    connection.On("GameChanged", RaiseGameChangedAsync);
    // A reconnect is a new connection: rejoin the group, then catch up on anything missed meanwhile.
    connection.Reconnected += async _ =>
    {
      await connection.InvokeAsync("JoinGame", gameId, playerId);
      await RaiseGameChangedAsync();
    };

    try
    {
      await connection.StartAsync(ct);
      await connection.InvokeAsync("JoinGame", gameId, playerId, ct);
      _connection = connection;
    }
    catch (Exception ex) when (ex is HttpRequestException or HubException or InvalidOperationException)
    {
      logger.LogInformation("No live updates for game {GameId}: {Reason}", gameId, ex.Message);
      await connection.DisposeAsync();
    }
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
