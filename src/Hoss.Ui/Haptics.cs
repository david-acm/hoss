namespace Hoss.Ui;

/// <summary>
/// How the table's vibrations reach the hand (docs/sound-and-haptics.md). On the web hoss-feedback.js vibrates through
/// the browser (<c>navigator.vibrate</c>). A host whose web view has none (the iOS app's WKWebView) passes
/// <paramref name="play"/>, which plays a named pattern (<c>deal</c>, <c>card</c>, <c>turn</c>, <c>win</c>, <c>loss</c>)
/// with the device's own haptics; <c>Layout/HostHaptics</c> hands it each pattern when hoss-feedback.js's scheduler says
/// it is due, so the taps keep the web's timing. Such a host may also pass <paramref name="check"/>: what its haptics
/// have done so far and what the device allows, shown under the Vibration switch (Components/SettingsSheet), so a
/// player on a phone that stays still can tell why without a Mac to read the device log.
/// </summary>
public sealed class Haptics(Func<string, Task>? play = null, Func<HapticsCheck>? check = null)
{
  /// <summary>The host plays the patterns; the browser's vibration is not used.</summary>
  public bool Native => play is not null;

  /// <summary>Plays <paramref name="pattern"/> with the host's haptics; the web never calls this.</summary>
  public Task PlayAsync(string pattern) => play is null ? Task.CompletedTask : play(pattern);

  /// <summary>The host's account of its haptics now, or null when it gives none (the web).</summary>
  public HapticsCheck? Check() => check?.Invoke();
}

/// <summary>
/// The host's haptics so far: <see cref="Played"/> patterns handed to the system this visit, whether the device is in
/// Low Power Mode (iOS then plays no haptics) and whether it has the hardware to play any.
/// </summary>
public sealed record HapticsCheck(int Played, bool LowPowerMode, bool CanVibrate);
