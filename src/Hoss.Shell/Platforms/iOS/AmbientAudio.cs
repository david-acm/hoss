using AVFoundation;
using Hoss.Shell.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Hoss.Shell;

/// <summary>
/// The app's audio session is Ambient, mixing with others (docs/sound-and-haptics.md): the web view's Web Audio, the
/// table's sounds, then follows the ring/silent switch (silent mode: vibration only, as the haptics play regardless)
/// and never stops the music or podcast the player has on. Set once at launch, before the page makes its AudioContext;
/// hoss-feedback.js asks the same of WebKit with <c>navigator.audioSession.type = 'ambient'</c>.
/// </summary>
internal static class AmbientAudio
{
  public static void Use()
  {
    try
    {
      var session = AVAudioSession.SharedInstance();
      if (!session.SetCategory(AVAudioSessionCategory.Ambient, AVAudioSessionCategoryOptions.MixWithOthers, out var error))
      {
        DeviceLog.Write(LogLevel.Warning, $"audio session: could not set ambient ({error?.LocalizedDescription})");
        return;
      }
      if (DeviceLog.Level() <= LogLevel.Information)
        DeviceLog.Write(LogLevel.Information, "audio session: ambient (mixes with others, follows the silent switch)");
    }
    catch (Exception ex)
    {
      // Sound is best effort: the app still opens, with the system's default session.
      DeviceLog.Write(LogLevel.Warning, $"audio session: could not set ambient ({ex.Message})");
    }
  }
}
