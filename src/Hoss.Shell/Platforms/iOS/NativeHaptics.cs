using System.Runtime.InteropServices;
using CoreFoundation;
using CoreHaptics;
using Foundation;
using Hoss.Ui;
using Hoss.Shell.Diagnostics;
using Microsoft.Extensions.Logging;
using UIKit;

namespace Hoss.Shell;

/// <summary>
/// The table's vibration patterns as UIKit haptics, for the web view that can't vibrate (WKWebView has no
/// navigator.vibrate). Hoss.Ui calls <see cref="PlayAsync"/> through AddHossUi's haptics hook, as hoss-feedback.js's
/// scheduler says each pattern is due, and only with the Vibration switch on. The mapping follows the feedback ladder
/// (docs/sound-and-haptics.md), in the system's own vocabulary: impacts for things landing, notifications for outcomes.
/// <c>deal</c>, <c>card</c>: a light impact; <c>turn</c>: two medium impacts 95 ms apart (the web's 35/60/35 ms knock);
/// the idle reminder at 15 / 30 / 60 s, firmer each time: <c>nudge</c> two light impacts 120 ms apart,
/// <c>nudgeagain</c> three medium ones, <c>nudgelast</c> the warning notification then two heavy impacts;
/// <c>trickwon</c>: light, then rigid 70 ms later; <c>tricklost</c>: one soft impact; <c>hoss</c>: medium impacts quickening, then a heavy one
/// (<c>doublehoss</c>: two more, ending harder); <c>handwon</c> / <c>handlost</c>: the success / warning notification;
/// <c>bigwon</c>: success, then a heavy impact; <c>biglost</c>: the error notification; <c>win</c>: success, three heavy
/// impacts rising, success again; <c>loss</c>: error, then one soft heavy impact; <c>slam</c> (the right bar hitting
/// the felt): a full heavy impact, then a rigid one 65 ms later. iOS plays nothing when the phone's
/// system haptics are off, in Low Power Mode, or on a device without a Taptic Engine; <see cref="Check"/> says which
/// (the settings sheet shows it under Vibration).
/// </summary>
internal static class NativeHaptics
{
  // Every pattern played is logged at Debug (CI's simulator check, HOSS_LOG_LEVEL=Debug), so a run without a haptic
  // engine still shows that the cue reached UIKit. A phone logs warnings only, so nothing per tap.
  private static readonly bool Logged = DeviceLog.Level() <= LogLevel.Debug;

  private static int _played;

  // Created on first use, on the main thread, and kept (and prepared after each use): a generator is cheap to fire and
  // slow to make.
  private static readonly Dictionary<UIImpactFeedbackStyle, UIImpactFeedbackGenerator> Impacts = [];
  private static UINotificationFeedbackGenerator? _notification;

  /// <summary>One step of a pattern: <see cref="At"/> ms after its start, a haptic.</summary>
  private sealed record Step(long At, Action Play);

  /// <summary>How many patterns have been played (the render probe's check that one got through).</summary>
  public static int Played => Volatile.Read(ref _played);

  public static Task PlayAsync(string pattern)
  {
    MainThread.BeginInvokeOnMainThread(() => Play(pattern));
    return Task.CompletedTask;
  }

  /// <summary>Each pattern's feel (logged) and steps; an unknown name has none.</summary>
  private static readonly Dictionary<string, (string Feel, Step[] Steps)> Patterns = new()
  {
    ["deal"] = ("a light impact", new[] { Impact(0, UIImpactFeedbackStyle.Light) }),
    ["card"] = ("a light impact", new[] { Impact(0, UIImpactFeedbackStyle.Light) }),
    ["turn"] = ("two medium impacts, 95 ms apart", new[] { Impact(0, UIImpactFeedbackStyle.Medium), Impact(95, UIImpactFeedbackStyle.Medium) }),
    ["nudge"] = ("two light impacts, 120 ms apart", new[] { Impact(0, UIImpactFeedbackStyle.Light, 1.0), Impact(120, UIImpactFeedbackStyle.Light, 1.0) }),
    ["nudgeagain"] = ("three medium impacts, 120 ms apart",
      new[] { Impact(0, UIImpactFeedbackStyle.Medium, 1.0), Impact(120, UIImpactFeedbackStyle.Medium, 1.0), Impact(240, UIImpactFeedbackStyle.Medium, 1.0) }),
    ["nudgelast"] = ("the warning notification, then two heavy impacts",
      new[] { Notify(0, UINotificationFeedbackType.Warning), Impact(260, UIImpactFeedbackStyle.Heavy, 1.0), Impact(400, UIImpactFeedbackStyle.Heavy, 1.0) }),
    ["trickwon"] = ("a light impact, then a rigid one", new[] { Impact(0, UIImpactFeedbackStyle.Light), Impact(70, UIImpactFeedbackStyle.Rigid) }),
    ["tricklost"] = ("a soft impact", new[] { Impact(0, UIImpactFeedbackStyle.Soft, 0.7) }),
    ["hoss"] = ("medium impacts quickening, then a heavy one", Roll(4).Append(Impact(290, UIImpactFeedbackStyle.Heavy, 0.8)).ToArray()),
    ["doublehoss"] = ("medium impacts quickening, then a hard heavy one", Roll(6).Append(Impact(380, UIImpactFeedbackStyle.Heavy, 1.0)).ToArray()),
    ["handwon"] = ("the success notification", new[] { Notify(0, UINotificationFeedbackType.Success) }),
    ["handlost"] = ("the warning notification", new[] { Notify(0, UINotificationFeedbackType.Warning) }),
    ["bigwon"] = ("the success notification, then a heavy impact",
      new[] { Notify(0, UINotificationFeedbackType.Success), Impact(200, UIImpactFeedbackStyle.Heavy, 1.0) }),
    ["biglost"] = ("the error notification", new[] { Notify(0, UINotificationFeedbackType.Error) }),
    ["win"] = ("the success notification, three heavy impacts rising, success again", new[]
    {
      Notify(0, UINotificationFeedbackType.Success), Impact(220, UIImpactFeedbackStyle.Heavy, 0.6),
      Impact(330, UIImpactFeedbackStyle.Heavy, 0.8), Impact(440, UIImpactFeedbackStyle.Heavy, 1.0),
      Notify(640, UINotificationFeedbackType.Success),
    }),
    ["loss"] = ("the error notification, then a soft heavy impact",
      new[] { Notify(0, UINotificationFeedbackType.Error), Impact(300, UIImpactFeedbackStyle.Heavy, 0.5) }),
    ["slam"] = ("a heavy impact, then a rigid one", new[] { Impact(0, UIImpactFeedbackStyle.Heavy, 1.0), Impact(65, UIImpactFeedbackStyle.Rigid, 0.6) }),
  };

  private static void Play(string pattern)
  {
    if (!Patterns.TryGetValue(pattern, out var found))
    {
      DeviceLog.Write(LogLevel.Warning, $"haptic: no native feel for '{pattern}'");
      return;
    }
    var (feel, steps) = found;
    steps[0].Play();
    foreach (var step in steps.Skip(1))
      DispatchQueue.MainQueue.DispatchAfter(new DispatchTime(DispatchTime.Now, step.At * 1_000_000), () => step.Play());
    if (Interlocked.Increment(ref _played) == 1)
    {
      // Once per launch, at the level a phone logs: Console.app on a Mac then shows the haptics reached iOS, and what
      // the phone allowed.
      var check = Check();
      DeviceLog.Write(LogLevel.Warning,
        $"haptic: first pattern handed to iOS ({pattern}); low power mode: {check.LowPowerMode}, haptics hardware: {check.CanVibrate}");
    }
    if (Logged)
      DeviceLog.Write(LogLevel.Debug, $"haptic: {pattern} ({feel})");
  }

  /// <summary>The Hoss roll: medium impacts at half strength, closer and closer (0, 90, 160, 215, 260, 300 ms).</summary>
  private static IEnumerable<Step> Roll(int taps) =>
    new long[] { 0, 90, 160, 215, 260, 300 }.Take(taps).Select(at => Impact(at, UIImpactFeedbackStyle.Medium, 0.5));

  private static Step Impact(long at, UIImpactFeedbackStyle style, double? intensity = null) => new(at, () =>
  {
    if (!Impacts.TryGetValue(style, out var generator))
      Impacts[style] = generator = NewImpact(style);
    if (intensity is { } strength)
      generator.ImpactOccurred(new NFloat(strength));
    else
      generator.ImpactOccurred();
    generator.Prepare();   // warm for the next one: the taps of a trick or a deal come seconds apart
  });

  private static Step Notify(long at, UINotificationFeedbackType type) => new(at, () =>
  {
    _notification ??= NewNotification();
    _notification.NotificationOccurred(type);
    _notification.Prepare();
  });

  // The generators are made with the plain constructors, attached to no view, on every iOS version. From iOS 17.5 the
  // bindings mark them obsolete in favour of GetFeedbackGenerator(view), which ties a generator to a view; the app used
  // that until build 80, and a whole TestFlight game on an iPhone 13 played no haptic at all while the simulator showed
  // every pattern reaching UIKit (a simulator has no Taptic Engine, so it can't say whether one is felt). The plain
  // constructors are what every iPhone app has vibrated with since iOS 10, are deprecated only from iOS 27, and need no
  // view, so a pattern never depends on which view controller is on top when the first one plays.
#pragma warning disable CA1422   // obsoleted on iOS 17.5 in the bindings: the plain constructors, on purpose (above)
  private static UIImpactFeedbackGenerator NewImpact(UIImpactFeedbackStyle style) => new(style);

  private static UINotificationFeedbackGenerator NewNotification() => new();
#pragma warning restore CA1422

  /// <summary>
  /// What the haptics did and what the phone allows, for the settings sheet's check (Hoss.Ui's <c>HapticsCheck</c>): a
  /// phone's own log needs a Mac to read, so this is where a tester sees whether the patterns reached iOS at all.
  /// </summary>
  public static HapticsCheck Check() => new(
    Played,
    NSProcessInfo.ProcessInfo.LowPowerModeEnabled,
    CHHapticEngine.GetHardwareCapabilities().SupportsHaptics);
}
