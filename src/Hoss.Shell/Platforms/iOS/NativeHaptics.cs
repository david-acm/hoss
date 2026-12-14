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

  // Created on first use, on the main thread, and kept: a generator is cheap to fire and slow to make.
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
    var feel = pattern switch
    {
      "deal" or "card" => Impact(ref _light, UIImpactFeedbackStyle.Light, "a light impact"),
      "turn" => Knock(),
      "win" => Notify(UINotificationFeedbackType.Success, "the success notification"),
      "loss" => Notify(UINotificationFeedbackType.Error, "the error notification"),
      _ => null,
    };
    if (feel is null)
    {
      DeviceLog.Write(LogLevel.Warning, $"haptic: no native feel for '{pattern}'");
      return;
    }
    Interlocked.Increment(ref _played);
    if (Logged)
      DeviceLog.Write(LogLevel.Debug, $"haptic: {pattern} ({feel})");
  }

  private static string Impact(ref UIImpactFeedbackGenerator? generator, UIImpactFeedbackStyle style, string feel)
  {
    generator ??= new UIImpactFeedbackGenerator(style);
    generator.ImpactOccurred();
    return feel;
  }

  private static string Knock()
  {
    Impact(ref _medium, UIImpactFeedbackStyle.Medium, "");
    DispatchQueue.MainQueue.DispatchAfter(new DispatchTime(DispatchTime.Now, KnockGapNanoseconds),
      () => Impact(ref _medium, UIImpactFeedbackStyle.Medium, ""));
    return "two medium impacts, 95 ms apart";
  }

  private static string Notify(UINotificationFeedbackType type, string feel)
  {
    _notification ??= new UINotificationFeedbackGenerator();
    _notification.NotificationOccurred(type);
    return feel;
  }
}
