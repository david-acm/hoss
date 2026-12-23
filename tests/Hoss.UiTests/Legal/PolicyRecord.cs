namespace Hoss.UiTests.Legal;

/// <summary>
/// The privacy policy as last recorded (#415): its effective date and the stored items its "What your browser keeps"
/// list names, kept in <c>privacy-stored-items.txt</c> next to this file. <see cref="Problem"/> fails a change to that
/// list that leaves the effective date where it was.
/// </summary>
public sealed record PolicyRecord(DateOnly Effective, IReadOnlyList<string> StoredItems)
{
  /// <summary>Reads the record: an <c>effective: December 22, 2026</c> line and one stored item a line.</summary>
  public static PolicyRecord Parse(string text) => throw new NotImplementedException();

  /// <summary>The policy's own way of writing its date, as in <c>OwnerDetails.EffectiveDate</c>.</summary>
  public static DateOnly ParseDate(string date) => throw new NotImplementedException();

  /// <summary>The record's text, as <see cref="Parse"/> reads it.</summary>
  public string Format() => throw new NotImplementedException();

  /// <summary>Nothing when the policy is in step with its record; otherwise what is wrong and what to do.</summary>
  public static string? Problem(PolicyRecord recorded, PolicyRecord current) => throw new NotImplementedException();
}
