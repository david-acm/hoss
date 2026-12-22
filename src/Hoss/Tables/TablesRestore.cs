using Hoss.Domain;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Polecat;
using Polecat.Linq;
using Polecat.Linq.Metadata;

namespace Hoss.Tables;

/// <summary>
/// The table count after a restart (docs/table-limits.md): with a limit set, the games changed in the last
/// <see cref="TablesInPlay.IdleAfter"/> are read once, before the host serves anything, and counted. Without a limit nothing is read; one set
/// later finds the count right, since every table in play has changed within those minutes. It also logs the
/// limits in force, at the start (when there is something to say) and whenever the configuration changes them.
/// </summary>
public sealed partial class TablesRestore(IDocumentStore store, TablesInPlay tables, IConfiguration configuration, ILogger<TablesRestore> log)
  : IHostedService, IDisposable
{
  /// <summary>How long the start waits for that read: a slow database must not keep the game down for a count.</summary>
  private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

  private IDisposable? _watching;
  private TableLimits _said = TableLimits.None;

  public async Task StartAsync(CancellationToken cancellationToken)
  {
    _watching = ChangeToken.OnChange(configuration.GetReloadToken, SayTheLimits);
    SayTheLimits();
    if (TableLimits.Read(configuration) is { Bots: 0, Friends: 0 })
      return;

    try
    {
      using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
      patience.CancelAfter(Patience);
      var since = tables.Clock.GetUtcNow() - TablesInPlay.IdleAfter;
      await using var session = store.QuerySession();
      foreach (var game in await session.Query<HossGame>().ModifiedSince(since).ToListAsync(patience.Token))
        tables.Restore(game);
      Restored(log, tables.Count);
    }
    catch (Exception e) when (!cancellationToken.IsCancellationRequested)
    {
      // The game matters more than the count: start anyway; each table counts again at its next change.
      NotRestored(log, e);
    }
  }

  public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

  public void Dispose() => _watching?.Dispose();

  private void SayTheLimits()
  {
    var limits = TableLimits.Read(configuration);
    if (Interlocked.Exchange(ref _said, limits) == limits)
      return;
    if (limits.Problem is { } problem)
      Unclear(log, limits.Bots, limits.Friends, problem);
    else
      InForce(log, limits.Bots, limits.Friends);
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Table limits in force: {BotLimit} for bot tables, {FriendLimit} with friends (0 is no limit)")]
  private static partial void InForce(ILogger logger, int botLimit, int friendLimit);

  [LoggerMessage(Level = LogLevel.Warning, Message = "Table limits in force: {BotLimit} for bot tables, {FriendLimit} with friends (0 is no limit); {Problem}")]
  private static partial void Unclear(ILogger logger, int botLimit, int friendLimit, string problem);

  [LoggerMessage(Level = LogLevel.Information, Message = "Counted {TablesInPlay} tables in play after the start")]
  private static partial void Restored(ILogger logger, int tablesInPlay);

  [LoggerMessage(Level = LogLevel.Warning, Message = "The tables in play could not be counted after the start; each counts again at its next change")]
  private static partial void NotRestored(ILogger logger, Exception exception);
}
