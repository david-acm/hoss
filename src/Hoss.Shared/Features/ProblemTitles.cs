namespace Hoss.Features;

/// <summary>
/// The ProblemDetails titles the server sends that are not a rule's error record (those are named after the
/// <c>IHossError</c> record): the page maps each to its own words.
/// </summary>
public static class ProblemTitles
{
  /// <summary>A seat move without the seat's token: 403 (docs/decisions/0005-seat-tokens.md).</summary>
  public const string SeatTokenRequired = nameof(SeatTokenRequired);

  /// <summary>The database could not be reached or a commit failed: 503 with <c>Retry-After</c> (#96).</summary>
  public const string DatabaseUnavailable = nameof(DatabaseUnavailable);

  /// <summary>
  /// Too many tables are in play to start another (docs/table-limits.md): 400 with a plain detail, so an app build that does not
  /// know this title still shows a sentence, and <c>Retry-After</c>. Only the ways to start a new table answer it.
  /// </summary>
  public const string TablesFull = nameof(TablesFull);

  /// <summary>As <see cref="TablesFull"/>, for a bot table while a new table with friends would still be let in.</summary>
  public const string BotTablesFull = nameof(BotTablesFull);

  /// <summary>A visit (or everyone together) sent more usage events than the limit allows: 429, nothing logged.</summary>
  public const string TooManyUsageEvents = nameof(TooManyUsageEvents);

  /// <summary>A client (or everyone together) went past a rate limit: 429 with <c>Retry-After</c> (docs/decisions/0012-rate-limits.md).</summary>
  public const string TooManyRequests = nameof(TooManyRequests);

  /// <summary>A usage event that is not on the list, or a flag that is not one of <c>HossFeatures</c>: 400.</summary>
  public const string UnknownUsageEvent = nameof(UnknownUsageEvent);
}
