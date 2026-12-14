using CoreFoundation;
using Hoss.Shell.Diagnostics;
using Microsoft.Extensions.Logging;
using UIKit;

namespace Hoss.Shell;

/// <summary>
/// The table's vibration patterns as UIKit haptics, for the web view that can't vibrate (WKWebView has no
/// navigator.vibrate). Hoss.Ui calls <see cref="PlayAsync"/> through AddHossUi's haptics hook, as hoss-feedback.js's
/// scheduler says each pattern is due, and only with the Vibration switch on. The mapping (docs/sound-and-haptics.md):
/// <c>deal</c>, <c>card</c>: a light impact; <c>turn</c>: two medium impacts 95 ms apart (the web's 35/60/35 ms
/// knock); <c>win</c>: the success notification; <c>loss</c>: the error notification. iOS plays nothing when the
/// phone's system haptics are off, in Low Power Mode, or on a device without a Taptic Engine.
/// </summary>
internal static class NativeHaptics
{
  /// <summary>The gap between the two knocks of <c>turn</c>: the web pattern's first tap and pause (35 + 60 ms).</summary>
  private const long KnockGapNanoseconds = 95_000_000;

  // Every pattern played is logged at Debug (CI's simulator check, HOSS_LOG_LEVEL=Debug), so a run without a haptic
  // engine still shows that the cue reached UIKit. A phone logs warnings only, so nothing per tap.
  private static readonly bool Logged = DeviceLog.Level() <= LogLevel.Debug;

  private static int _played;

  // Created on first use, on the main thread, for the app's page, and kept: a generator is cheap to fire and slow to make.
  private static UIImpactFeedbackGenerator? _light;
  private static UIImpactFeedbackGenerator? _medium;
  private static UINotificationFeedbackGenerator? _notification;

  /// <summary>How many patterns have been played (the render probe's check that one got through).</summary>
  public static int Played => Volatile.Read(ref _played);

  public static Task PlayAsync(string pattern)
  {
    MainThread.BeginInvokeOnMainThread(() => Play(pattern));
    return Task.CompletedTask;
  }

  private static void Play(string pattern)
  {
    if (pattern is not ("deal" or "card" or "turn" or "win" or "loss"))
    {
      DeviceLog.Write(LogLevel.Warning, $"haptic: no native feel for '{pattern}'");
      return;
    }
    var feel = pattern switch
    {
      "turn" => Knock(),
      "win" => Notify(UINotificationFeedbackType.Success, "the success notification"),
      "loss" => Notify(UINotificationFeedbackType.Error, "the error notification"),
      _ => Impact(ref _light, UIImpactFeedbackStyle.Light, "a light impact"),
    };
    if (feel is null)
    {
      DeviceLog.Write(LogLevel.Warning, $"haptic: no view to play '{pattern}' for yet");
      return;
    }
    Interlocked.Increment(ref _played);
    if (Logged)
      DeviceLog.Write(LogLevel.Debug, $"haptic: {pattern} ({feel})");
  }

  private static string? Impact(ref UIImpactFeedbackGenerator? generator, UIImpactFeedbackStyle style, string feel)
  {
    generator ??= NewImpact(style);
    if (generator is null)
      return null;
    generator.ImpactOccurred();
    return feel;
  }

  // iOS 17.5 ties a generator to the view it plays for (the constructors are obsolete there); earlier, the constructor.
  private static UIImpactFeedbackGenerator? NewImpact(UIImpactFeedbackStyle style)
  {
    if (OperatingSystem.IsIOSVersionAtLeast(17, 5))
      return View() is { } view ? UIImpactFeedbackGenerator.GetFeedbackGenerator(style, view) : null;
    return new UIImpactFeedbackGenerator(style);
  }

  private static UINotificationFeedbackGenerator? NewNotification()
  {
    if (OperatingSystem.IsIOSVersionAtLeast(17, 5))
      return View() is { } view ? UINotificationFeedbackGenerator.GetFeedbackGenerator(view) : null;
    return new UINotificationFeedbackGenerator();
  }

  /// <summary>The app's page (the web view's window), which the haptics play for.</summary>
  private static UIView? View() => Microsoft.Maui.ApplicationModel.Platform.GetCurrentUIViewController()?.View;

  private static string? Knock()
  {
    const string feel = "two medium impacts, 95 ms apart";
    if (Impact(ref _medium, UIImpactFeedbackStyle.Medium, feel) is null)
      return null;
    DispatchQueue.MainQueue.DispatchAfter(new DispatchTime(DispatchTime.Now, KnockGapNanoseconds),
      () => Impact(ref _medium, UIImpactFeedbackStyle.Medium, feel));
    return feel;
  }

  private static string? Notify(UINotificationFeedbackType type, string feel)
  {
    _notification ??= NewNotification();
    if (_notification is null)
      return null;
    _notification.NotificationOccurred(type);
    return feel;
  }
}
