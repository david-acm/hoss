namespace Hoss.Ui.Text;

/// <summary>
/// Which language a page speaks (owner's decision): with the <c>Spanish</c> feature flag off, English, whatever the
/// device says or the player once picked. With it on, the language the player picked in Settings, else the device's or
/// browser's first preferred language: any <c>es</c> or <c>es-*</c> is Spanish, anything else English. Pure.
/// </summary>
public static class LanguageChoice
{
  public static Language For(bool flagOn, string? picked, IReadOnlyList<string> preferred)
  {
    if (!flagOn)
      return Language.English;
    if (FromTag(picked) is { } chosen)
      return chosen;
    return preferred.Count > 0 && FromTag(preferred[0]) is { } device ? device : Language.English;
  }

  /// <summary>The language a BCP 47 tag names ("es-MX" is Spanish), or null for one Hoss doesn't speak.</summary>
  public static Language? FromTag(string? tag)
  {
    if (string.IsNullOrWhiteSpace(tag))
      return null;
    var primary = tag.Split('-', '_')[0];
    return primary.ToLowerInvariant() switch
    {
      "es" => Language.Spanish,
      "en" => Language.English,
      _ => null,
    };
  }
}
