namespace Hoss.Ui;

/// <summary>
/// How the table's vibrations reach the hand (docs/sound-and-haptics.md). On the web hoss-feedback.js vibrates through
/// the browser (<c>navigator.vibrate</c>). A host whose web view has none (the iOS app's WKWebView) passes
/// <paramref name="play"/>, which plays a named pattern (<c>deal</c>, <c>card</c>, <c>turn</c>, <c>win</c>, <c>loss</c>)
/// with the device's own haptics; <c>Layout/HostHaptics</c> hands it each pattern when hoss-feedback.js's scheduler says
/// it is due, so the taps keep the web's timing.
/// </summary>
public sealed class Haptics(Func<string, Task>? play = null)
{
  /// <summary>The host plays the patterns; the browser's vibration is not used.</summary>
  public bool Native => play is not null;

  /// <summary>Plays <paramref name="pattern"/> with the host's haptics; the web never calls this.</summary>
  public Task PlayAsync(string pattern) => play is null ? Task.CompletedTask : play(pattern);
}
