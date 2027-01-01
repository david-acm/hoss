using Hoss.Realtime;

namespace Hoss.Web;

/// <summary>
/// Keeps Azure from putting the server to sleep under a player at a quiet table (docs/deploy.md#a-quiet-table): Container
/// Apps goes by the requests that arrive (<c>scaleToZeroAfterSeconds</c>), and a page that waits in a lobby, or for someone
/// to think, makes none; its open connection doesn't count. So while someone has a game on screen
/// (<see cref="OpenPages.AnyoneThere"/>), the server asks its own public address for the liveness probe now and then: the
/// request comes in through the ingress, which counts it, and wakes no database. A page closed keeps nothing up, nor does a
/// seated player's behind another tab. Here and not in the page, so it holds for every app version already installed.
/// </summary>
public sealed class StayAwake(OpenPages pages, IConfiguration configuration, HttpMessageHandler handler, TimeProvider clock,
  ILogger<StayAwake> logger) : BackgroundService
{
  /// <summary>How often it asks: well inside the shortest sleep setting (dev's 5 minutes), so one lost request changes nothing.</summary>
  public static readonly TimeSpan Every = TimeSpan.FromMinutes(2);

  protected override async Task ExecuteAsync(CancellationToken stopping)
  {
    // Only Azure sets the address (infra/modules/workload.bicep), and only there does anything put the server to sleep.
    if (configuration[HostApiAddress.Setting] is not { Length: > 0 } setting)
      return;
    if (!Uri.TryCreate(setting, UriKind.Absolute, out var address) || (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp))
    {
      logger.LogWarning("{Setting} is no web address, so nothing keeps the server awake at a quiet table", HostApiAddress.Setting);
      return;
    }

    using var http = new HttpClient(handler, disposeHandler: false) { BaseAddress = address, Timeout = TimeSpan.FromSeconds(30) };
    var keeping = false;
    while (!stopping.IsCancellationRequested)
    {
      await Task.Delay(Every, clock, stopping).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      if (stopping.IsCancellationRequested)
        return;

      // Said as it starts and as it ends: the requests themselves are in no telemetry, and these tell them from other traffic.
      var anyone = pages.AnyoneThere;
      if (anyone != keeping)
        logger.LogInformation(anyone ? "Keeping the server awake: a game is on screen" : "No longer keeping the server awake: no game is on screen");
      keeping = anyone;
      if (anyone)
        await AskAsync(http, stopping);
    }
  }

  private async Task AskAsync(HttpClient http, CancellationToken stopping)
  {
    try
    {
      using var answer = await http.GetAsync(Health.LivePath, stopping);
    }
    catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
    {
      logger.LogInformation("The server could not reach its own address to stay awake: {Reason}", e.Message);
    }
  }
}
