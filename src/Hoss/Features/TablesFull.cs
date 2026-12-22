using System.Globalization;
using Hoss.Domain;
using Hoss.Tables;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Hoss.Features;

/// <summary>
/// The door for a new table (docs/table-limits.md), asked only by the two ways to start one: CreateGame and PlayWithBots (LEARN
/// TO PLAY included). Nothing at a table that exists asks it, and neither does a rematch.
/// </summary>
/// <remarks>
/// The refusal is a <b>400</b>, not a 429 or a 503: every app build since ADR 0010 shows a 400's plain detail for a title it does
/// not know, and "Something went wrong (429)" for anything else; no build sends a 400 again by itself.
/// </remarks>
public sealed partial class TablesFull(TablesInPlay tables, IConfiguration configuration, ILogger<TablesFull> log)
{
  /// <summary>Seconds a client is told to wait: places come free all the time, as games end and tables go quiet.</summary>
  public const int RetryAfterSeconds = 60;

  public const string Detail = "All tables are full right now. Please try again in a few minutes.";

  /// <summary>Takes a place for the new table <paramref name="game"/>, or answers why not.</summary>
  public ProblemHttpResult? TurnAway(TableKind kind, GameId game, HttpContext context)
  {
    var limits = TableLimits.Read(configuration);
    if (tables.TryOpen(game, kind, limits) == TableOpening.Opened)
      return null;

    TurnedAway(log, kind, limits.Bots, limits.Friends);
    context.Response.Headers.RetryAfter = RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: ProblemTitles.TablesFull, detail: Detail);
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Tables full: a new table ({Kind}) was turned away (limits: {BotLimit} bots, {FriendLimit} friends)")]
  private static partial void TurnedAway(ILogger logger, TableKind kind, int botLimit, int friendLimit);
}
