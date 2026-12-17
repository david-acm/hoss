using System.Globalization;
using System.Text;

namespace Hoss.Domain;

/// <summary>
/// The rules for a name a person types, in one place: JoinGame's decider (the one place a typed name is stored) and the
/// app, before it sends one. Names are shown to everyone with the game code. In order:
/// <list type="number">
/// <item><see cref="Normalize"/>: Unicode NFC; whitespace of any kind becomes a space; control and format characters
/// (zero-width characters, text-direction overrides and isolates) are dropped silently; runs of spaces collapse to one,
/// and the ends are trimmed.</item>
/// <item><see cref="Check"/>: empty is <see cref="PlayerNameRequired"/>; more than <see cref="MaxLength"/> characters as a
/// person counts them (text elements: an emoji with a skin tone, or a letter with its accents, is one) or more than
/// <see cref="MaxCodeUnits"/> UTF-16 code units is <see cref="PlayerNameTooLong"/>; a word on the short blocklist
/// (Domain/NameBlocklist.txt, which says how it matches) is <see cref="PlayerNameNotAllowed"/>.</item>
/// </list>
/// A name already at the table is the decider's own check, on the normalized name. A stored name is never checked again
/// (a rematch copies it), so a name kept before these rules stays.
/// </summary>
public static class PlayerName
{
  /// <summary>The most characters a name may have, as a person counts them.</summary>
  public const int MaxLength = 30;

  /// <summary>The most UTF-16 code units: a bound on what is stored however the characters are built.</summary>
  public const int MaxCodeUnits = 2 * MaxLength;

  private static readonly Lazy<Blocklist> List = new(Blocklist.Load);

  /// <summary>How many entries the blocklist has (a test keeps it short).</summary>
  public static int BlocklistSize => List.Value.Size;

  /// <summary>The name as it is stored: composed, without invisible characters, one space between words.</summary>
  public static string Normalize(string? typed)
  {
    if (string.IsNullOrEmpty(typed))
      return "";

    var composed = typed.IsNormalized(NormalizationForm.FormC) ? typed : typed.Normalize(NormalizationForm.FormC);
    var name = new StringBuilder(composed.Length);
    var space = false;
    foreach (var rune in composed.EnumerateRunes())
    {
      if (Rune.IsWhiteSpace(rune))
      {
        space = true;
        continue;
      }

      if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format)
        continue;

      if (space && name.Length > 0)
        name.Append(' ');
      space = false;
      name.Append(rune.ToString());
    }

    return name.ToString();
  }

  /// <summary>
  /// The rule a <see cref="Normalize">normalized</see> name breaks, or null when it may be used. Never carries the name.
  /// </summary>
  public static IHossError? Check(string normalized)
  {
    if (normalized.Length == 0)
      return new PlayerNameRequired();

    var length = new StringInfo(normalized).LengthInTextElements;
    if (length > MaxLength || normalized.Length > MaxCodeUnits)
      return new PlayerNameTooLong(length, MaxLength);

    return List.Value.Blocks(normalized) ? new PlayerNameNotAllowed() : null;
  }

  private sealed class Blocklist(HashSet<string> wholeWords, string[] anywhere)
  {
    public int Size => wholeWords.Count + anywhere.Length;

    public static Blocklist Load()
    {
      using var stream = typeof(PlayerName).Assembly.GetManifestResourceStream("Hoss.Domain.NameBlocklist.txt")
        ?? throw new InvalidOperationException("The name blocklist is not embedded in Hoss.Shared.");
      using var reader = new StreamReader(stream);
      var lines = reader.ReadToEnd().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
        .Where(line => !line.StartsWith('#'))
        .ToArray();

      return new Blocklist(
        [.. lines.Where(line => !line.StartsWith('*')).Select(line => LettersOf(Fold(line)))],
        [.. lines.Where(line => line.StartsWith('*')).Select(line => LettersOf(Fold(line[1..])))]);
    }

    public bool Blocks(string name)
    {
      var folded = Fold(name);
      var joined = LettersOf(folded);
      if (anywhere.Any(joined.Contains))
        return true;

      // A word between any separators, a space-separated part with its separators removed ("b.i.t.c.h"), and the whole
      // name with every separator removed ("f u c k").
      var words = SplitOnSeparators(folded)
        .Concat(folded.Split(' ').Select(LettersOf))
        .Append(joined);
      return words.Any(wholeWords.Contains);
    }
  }

  /// <summary>Lower case, accents removed, and the digits and signs that stand in for letters read as those letters.</summary>
  private static string Fold(string text)
  {
    var decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
    var folded = new StringBuilder(decomposed.Length);
    foreach (var c in decomposed)
    {
      if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
        continue;

      folded.Append(c switch
      {
        '0' => 'o',
        '1' => 'i',
        '3' => 'e',
        '4' or '@' => 'a',
        '5' or '$' => 's',
        _ => c,
      });
    }

    return folded.ToString();
  }

  private static string LettersOf(string text) => string.Concat(text.Where(char.IsLetter));

  private static IEnumerable<string> SplitOnSeparators(string text)
  {
    var word = new StringBuilder();
    foreach (var c in text)
    {
      if (char.IsLetter(c))
      {
        word.Append(c);
        continue;
      }

      if (word.Length > 0)
        yield return word.ToString();
      word.Clear();
    }

    if (word.Length > 0)
      yield return word.ToString();
  }
}
