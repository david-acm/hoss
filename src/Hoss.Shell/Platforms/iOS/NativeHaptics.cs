using System.Runtime.InteropServices;
using CoreFoundation;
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
/// the felt): a full heavy impact, then a rigid one 65 ms later; <c>heartbeat</c> (issue 372, beaten with its sound while the music is
/// muffled): medium then heavy 140 ms later; <c>decisive</c> (the card that decided the hand): a full heavy impact, then
/// rigid ones fading at 135 and 225 ms. iOS plays nothing when the phone's
/// system haptics are off, in Low Power Mode, or on a device without a Taptic Engine.
/// </summary>
internal static class NativeHaptics
{
  // Every pattern played is logged at Debug (CI's simulator check, HOSS_LOG_LEVEL=Debug), so a run without a haptic
  // engine still shows that the cue reached UIKit. A phone logs warnings only, so nothing per tap.
  private static readonly bool Logged = DeviceLog.Level() <= LogLevel.Debug;

  private static int _played;

  // Created on first use, on the main thread, for the app's page, and kept: a generator is cheap to fire and slow to make.
  private static readonly Dictionary<UIImpactFeedbackStyle, UIImpactFeedbackGenerator> Impacts = [];
  private static UINotificationFeedbackGenerator? _notification;

  /// <summary>One step of a pattern: <see cref="At"/> ms after its start, a haptic (false when there is no view yet).</summary>
  private sealed record Step(long At, Func<bool> Play);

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
    // The thrilling moments (issue 372): the heartbeat, in step with its sound, while the music is muffled; a hard hit
    // and two fading aftershocks as the card that decided the hand lands.
    ["heartbeat"] = ("a heartbeat: a soft medium impact, then a firmer one", new[] { Impact(0, UIImpactFeedbackStyle.Medium, 0.5), Impact(140, UIImpactFeedbackStyle.Heavy, 0.8) }),
    ["decisive"] = ("a hard heavy impact, then two fading rigid ones",
      new[] { Impact(0, UIImpactFeedbackStyle.Heavy, 1.0), Impact(135, UIImpactFeedbackStyle.Rigid, 0.7), Impact(225, UIImpactFeedbackStyle.Rigid, 0.4) }),
    // The result of a hand on the line: a medium impact with each of the wah-wah's first three notes and a long low
    // buzz (soft impacts close together) with its last, for a loss; three heavy impacts with the celebration for a win.
    ["wahwah"] = ("three medium impacts 380 ms apart, then a long low buzz: soft impacts 50 ms apart for 650 ms",
      new[] { Impact(0, UIImpactFeedbackStyle.Medium, 0.7), Impact(380, UIImpactFeedbackStyle.Medium, 0.7), Impact(760, UIImpactFeedbackStyle.Medium, 0.7) }
        .Concat(Enumerable.Range(0, 14).Select(i => Impact(1140 + i * 50, UIImpactFeedbackStyle.Soft, 0.6))).ToArray()),
    ["triumph"] = ("three heavy impacts", new[] { Impact(0, UIImpactFeedbackStyle.Heavy, 1.0), Impact(160, UIImpactFeedbackStyle.Heavy, 1.0), Impact(320, UIImpactFeedbackStyle.Heavy, 1.0) }),
  };

  private static void Play(string pattern)
  {
    if (!Patterns.TryGetValue(pattern, out var found))
    {
      DeviceLog.Write(LogLevel.Warning, $"haptic: no native feel for '{pattern}'");
      return;
    }
    var (feel, steps) = found;
    if (!steps[0].Play())
    {
      DeviceLog.Write(LogLevel.Warning, $"haptic: no view to play '{pattern}' for yet");
      return;
    }
    foreach (var step in steps.Skip(1))
      DispatchQueue.MainQueue.DispatchAfter(new DispatchTime(DispatchTime.Now, step.At * 1_000_000), () => step.Play());
    Interlocked.Increment(ref _played);
    if (Logged)
      DeviceLog.Write(LogLevel.Debug, $"haptic: {pattern} ({feel})");
  }

  /// <summary>The Hoss roll: medium impacts at half strength, closer and closer (0, 90, 160, 215, 260, 300 ms).</summary>
  private static IEnumerable<Step> Roll(int taps) =>
    new long[] { 0, 90, 160, 215, 260, 300 }.Take(taps).Select(at => Impact(at, UIImpactFeedbackStyle.Medium, 0.5));

  private static Step Impact(long at, UIImpactFeedbackStyle style, double? intensity = null) => new(at, () =>
  {
    if (!Impacts.TryGetValue(style, out var generator))
    {
      if (NewImpact(style) is not { } made)
        return false;
      Impacts[style] = generator = made;
    }
    if (intensity is { } strength)
      generator.ImpactOccurred(new NFloat(strength));
    else
      generator.ImpactOccurred();
    return true;
  });

  private static Step Notify(long at, UINotificationFeedbackType type) => new(at, () =>
  {
    _notification ??= NewNotification();
    _notification?.NotificationOccurred(type);
    return _notification is not null;
  });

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
}
