using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Hoss.WebTests.Harness;

/// <summary>
/// A logger provider that keeps every structured entry the host writes (category, level, named properties), so
/// a test can prove a log line exists — the domain telemetry can't vanish in a refactor unnoticed.
/// </summary>
public sealed class CapturedLogs : ILoggerProvider
{
  private readonly ConcurrentQueue<LogEntry> _entries = new();
  private TaskCompletionSource _logged = NewSignal();

  public IReadOnlyList<LogEntry> For<TCategory>() =>
    [.. _entries.Where(e => e.Category == typeof(TCategory).FullName)];

  public IReadOnlyList<LogEntry> All => [.. _entries];

  public void Clear() => _entries.Clear();

  /// <summary>
  /// Waits for an entry matching <paramref name="match"/> (one written after the action a test tracked returned, such as
  /// an error policy's own line), up to <paramref name="patience"/>; returns the matching entries either way.
  /// </summary>
  public async Task<IReadOnlyList<LogEntry>> WaitForAsync(Func<LogEntry, bool> match, TimeSpan patience)
  {
    using var window = new CancellationTokenSource(patience);
    while (true)
    {
      var logged = Volatile.Read(ref _logged).Task;   // taken before looking, so no entry is missed
      if (_entries.Any(match))
        return [.. _entries.Where(match)];
      try
      {
        await logged.WaitAsync(window.Token);
      }
      catch (OperationCanceledException) when (window.IsCancellationRequested)
      {
        return [.. _entries.Where(match)];
      }
    }
  }

  public ILogger CreateLogger(string categoryName) => new Logger(categoryName, this);

  private void Add(LogEntry entry)
  {
    _entries.Enqueue(entry);
    Interlocked.Exchange(ref _logged, NewSignal()).TrySetResult();
  }

  private static TaskCompletionSource NewSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);

  public void Dispose() { }

  private sealed class Logger(string category, CapturedLogs logs) : ILogger
  {
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
      logs.Add(new LogEntry(category, logLevel, state is IEnumerable<KeyValuePair<string, object?>> pairs
        ? pairs.ToDictionary(p => p.Key, p => p.Value)
        : new Dictionary<string, object?>(), Hoss.Telemetry.VisitScope.Current, Hoss.Telemetry.VisitScope.CurrentDevice));
  }
}

/// <summary>
/// One written line. <see cref="Visit"/> is the visit the line was written in (<c>VisitScope.Current</c>, from the
/// request's <c>X-Hoss-Visit</c> header): what the telemetry's log processor stamps on it as <c>VisitId</c>; <see cref="Device"/>
/// the device it came from (<c>X-Hoss-Device</c>), stamped as <c>enduser.pseudo.id</c>.
/// </summary>
public sealed record LogEntry(string Category, LogLevel Level, IReadOnlyDictionary<string, object?> Properties, Guid? Visit = null, Guid? Device = null);
