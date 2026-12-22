using System.Text.RegularExpressions;

namespace Hoss.Load;

/// <summary>
/// Times every HTTP call a virtual person's client makes (the game's API and the hub's negotiate), by route: the method
/// and the path with the game code and player id replaced by <c>{id}</c> / <c>{playerId}</c>, no query. A call with no
/// answer (a dropped connection, a timeout) is recorded as <c>no-answer</c> and passed on as the exception it was.
/// </summary>
public sealed partial class MeasuringHandler(Measurements measurements, TimeProvider clock) : DelegatingHandler
{
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
  {
    var route = RouteOf(request.Method, request.RequestUri);
    var started = clock.GetTimestamp();
    try
    {
      var response = await base.SendAsync(request, cancellationToken);
      var status = (int)response.StatusCode;
      measurements.Record(Measurements.Route + route, clock.GetElapsedTime(started), status.ToString(System.Globalization.CultureInfo.InvariantCulture), Failed(status));
      return response;
    }
    catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
    {
      measurements.Record(Measurements.Route + route, clock.GetElapsedTime(started), "no-answer", failed: true);
      throw;
    }
  }

  /// <summary>
  /// A failed call: a server error, or a client error other than 409 (a command that lost a race with another on the same
  /// game: the client retries it, so it is counted by status, not as an error).
  /// </summary>
  public static bool Failed(int status) => status >= 400 && status != 409;

  /// <summary><c>POST /api/games/{id}/players/{playerId}/cards</c> for <c>POST https://host/api/games/1234/players/2/cards?x=1</c>.</summary>
  public static string RouteOf(HttpMethod method, Uri? uri)
  {
    var path = uri is null ? "" : uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString.Split('?')[0];
    if (!path.StartsWith('/'))
      path = "/" + path;
    path = Game().Replace(path, "/games/{id}");
    path = Player().Replace(path, "/players/{playerId}");
    return $"{method.Method} {path.TrimEnd('/')}";
  }

  [GeneratedRegex(@"/games/\d+(?=/|$)")]
  private static partial Regex Game();

  [GeneratedRegex(@"/players/\d+(?=/|$)")]
  private static partial Regex Player();
}

/// <summary>
/// Times one step of a virtual table (a move, a join): its name, how long, and whether it worked. A step the run's end
/// cancelled is recorded as <c>cancelled</c>, not as a failure.
/// </summary>
public static class Timed
{
  public static async Task<bool> StepAsync(Measurements measurements, TimeProvider clock, string step, Func<Task<bool>> run)
  {
    var started = clock.GetTimestamp();
    var outcome = "failed";
    try
    {
      var ok = await run();
      outcome = ok ? "ok" : "failed";
      return ok;
    }
    catch (OperationCanceledException)
    {
      outcome = "cancelled";
      throw;
    }
    finally
    {
      measurements.Record(Measurements.Step + step, clock.GetElapsedTime(started), outcome, failed: outcome == "failed");
    }
  }
}
