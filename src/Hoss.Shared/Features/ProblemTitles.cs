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
}
