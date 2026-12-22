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

  public const string AllDetail = "All tables are full right now. Please try again in a few minutes.";
  public const string BotsDetail = "Bot tables are full right now. You can still play with friends, or try again in a few minutes.";

  /// <summary>Takes a place for the new table <paramref name="game"/>, or answers why not.</summary>
  public ProblemHttpResult? TurnAway(TableKind kind, GameId game, HttpContext context)
  {
    var limits = TableLimits.Read(configuration);
    var opening = tables.TryOpen(game, kind, limits);
    if (opening == TableOpening.Opened)
      return null;

    var botsOnly = opening == TableOpening.BotsFull;
    TurnedAway(log, kind, botsOnly, limits.Bots, limits.Friends);
    context.Response.Headers.RetryAfter = RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);
    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest,
      title: botsOnly ? ProblemTitles.BotTablesFull : ProblemTitles.TablesFull, detail: botsOnly ? BotsDetail : AllDetail);
  }

  [LoggerMessage(Level = LogLevel.Information, Message = "Tables full: a new table ({Kind}) was turned away (friends still let in: {FriendsLetIn}; limits: {BotLimit} bots, {FriendLimit} friends)")]
  private static partial void TurnedAway(ILogger logger, TableKind kind, bool friendsLetIn, int botLimit, int friendLimit);
}
