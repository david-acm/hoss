using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Hoss.WebTests.Harness.Chaos;

/// <summary>
/// The server's side of every API call on the chaos hosts: the outermost middleware records each <c>/api/</c> request
/// and the status it finally got (an exception that escapes everything counts as the 500 the client receives). What
/// the steady-state "no 5xx" check reads, whoever made the call (a player, an arrange helper, a second instance).
/// </summary>
public sealed class ChaosResponses
{
  private readonly ConcurrentQueue<ChaosExchange> _exchanges = new();

  public IReadOnlyList<ChaosExchange> All => [.. _exchanges];

  public void Clear() => _exchanges.Clear();

  public IStartupFilter Middleware() => new Filter(this);

  private sealed class Filter(ChaosResponses responses) : IStartupFilter
  {
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
      app.Use(async (context, call) =>
      {
        if (!context.Request.Path.StartsWithSegments("/api"))
        {
          await call(context);
          return;
        }

        var line = $"{context.Request.Method} {context.Request.Path}";
        try
        {
          await call(context);
          responses._exchanges.Enqueue(new ChaosExchange(line, (System.Net.HttpStatusCode)context.Response.StatusCode));
        }
        catch
        {
          responses._exchanges.Enqueue(new ChaosExchange(line, System.Net.HttpStatusCode.InternalServerError));
          throw;
        }
      });
      next(app);
    };
  }
}
