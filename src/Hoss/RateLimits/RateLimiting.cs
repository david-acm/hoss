using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hoss.Features;
using Hoss.Features.GetFeatures;
using Hoss.Features.RateLimits;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hoss.RateLimits;

/// <summary>
/// The rate limits on the wire (docs/decisions/0011-rate-limits.md): each limited request takes from the
/// <see cref="RequestBudget"/>. Over a limit, with the <c>RateLimits</c> flag on, it answers <b>429</b> with a
/// <c>TooManyRequests</c> ProblemDetails and <c>Retry-After</c>; with the flag off (the default) it goes through and the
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
    var flags = services.GetRequiredService<FeatureFlags>();
    var relay = services.GetService<RelayKey>();
    var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(Category);

    return app.Use(async (context, next) =>
    {
      if (RateLimitRules.ActionFor(context.Request.Method, context.Request.Path.Value) is not { } action)
      {
        await next(context);
        return;
      }

      // The web pages' own calls come from this host's address, not the player's: overall limits only (RelayKey).
      var client = relay?.Proves(context.Request.Headers[RelayKey.Header]) == true ? null : ClientAddress.Of(context);
      var verdict = budget.Take(action, client);
      if (verdict.IsAllowed)
      {
        await next(context);
        return;
      }

      var enforced = flags.IsOn(HossFeatures.RateLimits);
      if (verdict.FirstRefusal)
        Refused(logger, action, verdict.RefusedBy!.Name, client is null ? "pages" : Tag(client), enforced);
      if (!enforced)
      {
        await next(context);
        return;
      }

      context.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(verdict.RetryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
      await TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: ProblemTitles.TooManyRequests,
        detail: "Too many requests. Wait a minute and try again.").ExecuteAsync(context);
    });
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
