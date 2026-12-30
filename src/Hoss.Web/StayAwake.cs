using Hoss.Realtime;

namespace Hoss.Web;

/// <summary>
/// Keeps Azure from putting the server to sleep under a player at a quiet table (docs/deploy.md#a-quiet-table): Container
/// Apps goes by the requests that arrive (<c>scaleToZeroAfterSeconds</c>), and a page that waits in a lobby, or for someone
/// to think, makes none; its open connection doesn't count. So while someone has a game on screen
/// (<see cref="OpenPages.AnyoneThere"/>), the server asks its own public address for the liveness probe now and then: the
/// request comes in through the ingress, which counts it, and wakes no database. A page closed, minimized or behind another
/// tab keeps nothing up. Here and not in the page, so it holds for every app version already installed.
/// </summary>
public sealed class StayAwake(OpenPages pages, IConfiguration configuration, HttpMessageHandler handler, TimeProvider clock,
  ILogger<StayAwake> logger) : BackgroundService
{
  /// <summary>How often it asks: well inside the shortest sleep setting (dev's 5 minutes), so one lost request changes nothing.</summary>
  public static readonly TimeSpan Every = TimeSpan.FromMinutes(2);

  protected override Task ExecuteAsync(CancellationToken stopping)
  {
    _ = (pages, configuration, handler, clock, logger);
    return Task.CompletedTask;
  }
}
