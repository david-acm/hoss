using Microsoft.Extensions.Logging;

namespace Hoss.Shell.Diagnostics;

/// <summary>
/// The app's log, on the device console: os_log (Console.app on a Mac, <c>log stream</c> on a simulator) and stderr
/// (<c>xcrun simctl launch --console-pty</c>). A failure at startup or in a render shows up here instead of only as an
/// empty screen. Never logs a player's name, a seat token or anything a page typed (docs/telemetry.md).
/// </summary>
internal static class DeviceLog
{
  /// <summary>The prefix of every line, so a filter finds the app's own lines among the system's.</summary>
  public const string Prefix = "[Hoss]";

  public static void Write(LogLevel level, string message)
  {
    var line = $"{Prefix} {level}: {message}";
    // Fully qualified: in this SDK a bare OSLog is the OSLog framework's namespace, not CoreFoundation's logger.
    global::CoreFoundation.OSLog.Default.Log(
      level >= LogLevel.Error ? global::CoreFoundation.OSLogLevel.Error : global::CoreFoundation.OSLogLevel.Default, line);
    Console.Error.WriteLine(line);
  }

  /// <summary>
  /// How much to log: <c>HOSS_LOG_LEVEL</c> from the environment (a simulator run sets it with
  /// <c>SIMCTL_CHILD_HOSS_LOG_LEVEL</c>), else warnings and errors only.
  /// </summary>
  public static LogLevel Level() =>
    Enum.TryParse<LogLevel>(Environment.GetEnvironmentVariable("HOSS_LOG_LEVEL"), ignoreCase: true, out var level)
      ? level
      : LogLevel.Warning;

  /// <summary>Exceptions nothing else caught: logged before the process dies, so the crash has a reason.</summary>
  public static void CatchUnhandled()
  {
    AppDomain.CurrentDomain.UnhandledException += (_, e) =>
      Write(LogLevel.Critical, $"Unhandled exception (terminating: {e.IsTerminating}): {e.ExceptionObject}");
    TaskScheduler.UnobservedTaskException += (_, e) =>
      Write(LogLevel.Error, $"Unobserved task exception: {e.Exception}");
    ObjCRuntime.Runtime.MarshalManagedException += (_, e) =>
      Write(LogLevel.Critical, $"Managed exception crossing into native code: {e.Exception}");
  }
}

/// <summary>Routes every <see cref="ILogger"/> of the app (BlazorWebView's included) to <see cref="DeviceLog"/>.</summary>
internal sealed class DeviceLogProvider(LogLevel minimum) : ILoggerProvider
{
  public ILogger CreateLogger(string categoryName) => new DeviceLogger(categoryName, minimum);

  public void Dispose()
  {
  }

  private sealed class DeviceLogger(string category, LogLevel minimum) : ILogger
  {
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None && logLevel >= minimum;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
      if (!IsEnabled(logLevel))
        return;
      DeviceLog.Write(logLevel, exception is null
        ? $"{category}: {formatter(state, exception)}"
        : $"{category}: {formatter(state, exception)}{Environment.NewLine}{exception}");
    }
  }
}
