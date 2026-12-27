using Hoss.Features.GetFeatures;
using Hoss.Ui.Table;
using Hoss.Ui.Theme;
using Microsoft.JSInterop;

namespace Hoss.Ui;

/// <summary>
/// Plays the table's cues in the browser (wwwroot/hoss-feedback.js, docs/sound-and-haptics.md), behind the player's Sound and
/// Vibration switches. One per table page, which disposes it. Best effort: without a browser to play it, the banner and the
/// motion still say it.
/// </summary>
public sealed class CuePlayer(IJSRuntime js, GameSettings settings, ThemeService themes, FeatureFlags flags) : IAsyncDisposable
{
  private IJSObjectReference? _module;
  private bool _soundWanted;

  /// <summary>
  /// Tells hoss-feedback.js whether sound is wanted, whenever that changes (Sound is on from the start): browsers start
  /// audio only in a tap, so the module starts it on the player's next tap and the first sound after it plays.
  /// </summary>
  public async Task WantSoundAsync()
  {
    var wanted = settings.Sound;
    if (wanted == _soundWanted)
      return;
    try
    {
      await (await ModuleAsync()).InvokeVoidAsync("want", wanted);
      _soundWanted = wanted;
    }
    catch (Exception e) when (IsNoBrowser(e))
    {
      // No browser to tell (prerendering, a lost circuit): the next sound simply waits for a tap.
    }
  }

  /// <summary>Sends the cue to hoss-feedback.js: its sounds with Sound on, its vibrations with Vibration on; nothing with both off.</summary>
  public async Task PlayAsync(TableCue cue)
  {
    var tones = settings.Sound ? cue.Tones : [];
    var buzzes = settings.Vibration ? cue.Buzzes : [];
    if (tones.Count == 0 && buzzes.Count == 0)
      return;

    try
    {
      await (await ModuleAsync()).InvokeVoidAsync("play",
        tones.Select(t => new ToneCall(t.Sound.ToString().ToLowerInvariant(), (int)t.At.TotalMilliseconds)).ToArray(),
        buzzes.Select(b => new BuzzCall(b.Pattern.ToString().ToLowerInvariant(), (int)b.At.TotalMilliseconds)).ToArray(),
        SoundSet);
    }
    catch (Exception e) when (IsNoBrowser(e))
    {
      // No sound without a browser to play it.
    }
  }

  public async ValueTask DisposeAsync()
  {
    if (_module is null)
      return;
    try
    {
      await _module.DisposeAsync();
    }
    catch (JSDisconnectedException)
    {
      // The circuit is gone, and the module with it.
    }
  }

  /// <summary>
  /// The cue set hoss-feedback.js plays: the theme's own, or neon's on every theme while the ThemeSounds feature flag is
  /// off (docs/feature-flags.md).
  /// </summary>
  private string SoundSet => flags.IsOn(HossFeatures.ThemeSounds) ? themes.Current.Name : HossThemes.Neon.Name;

  private async ValueTask<IJSObjectReference> ModuleAsync() =>
    _module ??= await js.InvokeAsync<IJSObjectReference>("import", "./_content/Hoss.Ui/hoss-feedback.js");

  private static bool IsNoBrowser(Exception e) => e is JSException or JSDisconnectedException or InvalidOperationException or TaskCanceledException;

  private sealed record ToneCall(string Sound, int At);

  private sealed record BuzzCall(string Pattern, int At);
}
