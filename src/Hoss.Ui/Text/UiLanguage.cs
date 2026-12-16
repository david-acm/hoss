namespace Hoss.Ui.Text;

/// <summary>
/// The language of this circuit's pages (scoped), as <see cref="Theme.ThemeService"/> holds the theme.
/// <see cref="Layout.LanguageProvider"/> sets it before the first paint (<see cref="Use"/>, nothing remembered) and
/// cascades its <see cref="Words"/>; the settings sheet's language row is the player's own pick (<see cref="Pick"/>),
/// the only thing that is remembered on the device.
/// </summary>
public sealed class UiLanguage
{
  public Language Current { get; private set; } = Language.English;

  public Words Words => Words.For(Current);

  /// <summary>The language changed: re-render.</summary>
  public event Action? Changed;

  /// <summary>The player picked a language in Settings: remember it.</summary>
  public event Action<Language>? Picked;

  /// <summary>Speak <paramref name="language"/> (detected, or the flag switched): nothing is remembered.</summary>
  public void Use(Language language)
  {
    if (language == Current)
      return;
    Current = language;
    Changed?.Invoke();
  }

  /// <summary>The player's own choice: spoken at once and remembered on this device.</summary>
  public void Pick(Language language)
  {
    Use(language);
    Picked?.Invoke(language);
  }
}
