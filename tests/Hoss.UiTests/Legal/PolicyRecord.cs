using System.Globalization;

namespace Hoss.UiTests.Legal;

/// <summary>
/// The privacy policy as last recorded (#415): its effective date and the stored items its "What your browser keeps"
/// list names, kept in <c>privacy-stored-items.txt</c> next to this file. <see cref="Problem"/> fails a change to that
/// list that leaves the effective date where it was.
/// </summary>
public sealed record PolicyRecord(DateOnly Effective, IReadOnlyList<string> StoredItems)
{
  private const string DateFormat = "MMMM d, yyyy";
  private const string EffectivePrefix = "effective:";

  /// <summary>Reads the record: an <c>effective: December 22, 2026</c> line and one stored item a line.</summary>
  public static PolicyRecord Parse(string text)
  {
    var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('#')).ToList();
    var effective = lines.SingleOrDefault(l => l.StartsWith(EffectivePrefix, StringComparison.Ordinal))
      ?? throw new FormatException($"The record has no '{EffectivePrefix}' line.");

    return new(ParseDate(effective[EffectivePrefix.Length..].Trim()), lines.Where(l => l != effective).ToList());
  }

  /// <summary>The policy's own way of writing its date, as in <c>OwnerDetails.EffectiveDate</c>.</summary>
  public static DateOnly ParseDate(string date) => DateOnly.ParseExact(date, DateFormat, CultureInfo.InvariantCulture);

  /// <summary>The record's text, as <see cref="Parse"/> reads it.</summary>
  public string Format() =>
    string.Join('\n', [$"{EffectivePrefix} {Written(Effective)}", .. StoredItems.Order(StringComparer.Ordinal)]) + "\n";

  /// <summary>Nothing when the policy is in step with its record; otherwise what is wrong and what to do.</summary>
  public static string? Problem(PolicyRecord recorded, PolicyRecord current)
  {
    var added = current.StoredItems.Except(recorded.StoredItems).Order(StringComparer.Ordinal).ToList();
    var removed = recorded.StoredItems.Except(current.StoredItems).Order(StringComparer.Ordinal).ToList();
    var changed = added.Count + removed.Count > 0;

    if (current.Effective == recorded.Effective)
      return changed
        ? $"The privacy policy's stored items changed ({Changes(added, removed)}) but its effective date is still " +
          $"{Written(recorded.Effective)}. Move OwnerDetails.EffectiveDate (the owner's date). Leave " +
          "tests/Hoss.UiTests/Legal/privacy-stored-items.txt as it is: it changes only in the PR that moves the date, " +
          "and this test then prints the new record."
        : null;

    if (current.Effective < recorded.Effective)
      return $"The privacy policy's effective date ({Written(current.Effective)}) is earlier than the recorded one " +
        $"({Written(recorded.Effective)}).";

    return "The privacy policy's effective date moved: record the policy as it is now in " +
      $"tests/Hoss.UiTests/Legal/privacy-stored-items.txt, below its comment lines:\n{current.Format()}";
  }

  private static string Written(DateOnly date) => date.ToString(DateFormat, CultureInfo.InvariantCulture);

  private static string Changes(List<string> added, List<string> removed) =>
    string.Join("; ", new[]
      {
        added.Count > 0 ? "added " + string.Join(", ", added) : null,
        removed.Count > 0 ? "removed " + string.Join(", ", removed) : null,
      }.OfType<string>());
}
