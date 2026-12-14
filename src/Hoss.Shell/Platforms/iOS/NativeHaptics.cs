namespace Hoss.Shell;

internal static class NativeHaptics
{
  public const string Logged = "haptic: ";

  public static int Played => 0;

  public static Task PlayAsync(string pattern) => Task.CompletedTask;
}
