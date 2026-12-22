using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hoss.Features;
using Hoss.Features.GetFeatures;
using Hoss.Features.RateLimits;
using Hoss.Features.Usage;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hoss.RateLimits;

/// <summary>
/// The rate limits on the wire (docs/decisions/0012-rate-limits.md): each limited request takes from the
/// <see cref="RequestBudget"/>, and each live connection counts in <see cref="LiveConnections"/> while it is open. Over a limit, with the <c>RateLimits</c> flag on, it answers <b>429</b> with a
/// <c>TooManyRequests</c> ProblemDetails and <c>Retry-After</c> (the default, production); with the flag off (staging,
/// dev, load tests) it goes through and the
/// first refusal per limit, client and window is logged, so the limits can be tuned before they bite.
/// </summary>
public static partial class RateLimiting
{
  /// <summary>The log category of the refusal lines.</summary>
  public const string Category = "Hoss.RateLimits";

  /// <summary>Salts <see cref="Tag"/>, so a log line can't be matched to an address outside this process.</summary>
  private static readonly byte[] TagSalt = RandomNumberGenerator.GetBytes(32);

  public static IApplicationBuilder UseHossRateLimits(this IApplicationBuilder app)
  {
    var services = app.ApplicationServices;
    var budget = services.GetRequiredService<RequestBudget>();
    var live = services.GetRequiredService<LiveConnections>();
    var flags = services.GetRequiredService<FeatureFlags>();
    var relay = services.GetService<RelayKey>();
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(Category);

    return app.Use(async (context, next) =>
    {
      var request = context.Request;
      // The web pages' own calls (and the host's own game-hub connections) come from this host's address, not the
      // player's (RelayKey).
      var relayed = relay?.Proves(request.Headers[RelayKey.Header]) == true;
      var liveRequest = RateLimitRules.LiveRequestFor(request.Method, request.Path.Value, request.Query.ContainsKey("id"));

      if (liveRequest == LiveRequest.Transport)
      {
        if (relayed)
        {
          await next(context);
          return;
        }

        using (live.Open(ClientAddress.Of(context)))
          await next(context);
        return;
      }

      if (liveRequest == LiveRequest.Negotiate && !relayed)
      {
        var address = ClientAddress.Of(context);
        if (await RefusedAsync(context, LimitedAction.Live, live.Admit(address), Tag(address)))
          return;
      }

      if (RateLimitRules.ActionFor(request.Method, request.Path.Value) is not { } action)
      {
        await next(context);
        return;
      }

      var client = RateLimitRules.ClientOf(action, relayed, request.Headers[Visit.Header], ClientAddress.Of(context));
      if (await RefusedAsync(context, action, budget.Take(action, client), client is null ? "pages" : Tag(client)))
        return;

      await next(context);
    });

    // Logs a refusal's first time, and answers 429 when the flag is on: true when the request was refused.
    async Task<bool> RefusedAsync(HttpContext context, LimitedAction action, Verdict verdict, string client)
    {
      if (verdict.IsAllowed)
        return false;

      var enforced = flags.IsOn(HossFeatures.RateLimits);
      if (verdict.FirstRefusal)
        Refused(logger, action, verdict.RefusedBy!.Name, client, enforced);
      if (!enforced)
        return false;

      context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(verdict.RetryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
      await TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: ProblemTitles.TooManyRequests,
        detail: "Too many requests. Wait a minute and try again.").ExecuteAsync(context);
      return true;
    }
  }

  /// <summary>
  /// Stands for a client in the log without its address (docs/privacy-inventory.md): 8 hex characters of a salted hash, the
  /// same for one client within this process's lifetime, so a line can be grouped by client but not traced to one.
  /// </summary>
  private static string Tag(string client) =>
    Convert.ToHexString(HMACSHA256.HashData(TagSalt, Encoding.UTF8.GetBytes(client)), 0, 4);

  [LoggerMessage(Level = LogLevel.Warning,
    Message = "Rate limit {Limit} reached on {Action} by client {Client}; enforced: {Enforced}")]
  private static partial void Refused(ILogger logger, LimitedAction action, string limit, string client, bool enforced);
}
