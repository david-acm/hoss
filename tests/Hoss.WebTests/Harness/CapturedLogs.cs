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

  public IReadOnlyList<LogEntry> For<TCategory>() =>
    [.. _entries.Where(e => e.Category == typeof(TCategory).FullName)];

  public IReadOnlyList<LogEntry> All => [.. _entries];

  public void Clear() => _entries.Clear();

  public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _entries);

  public void Dispose() { }

  private sealed class Logger(string category, ConcurrentQueue<LogEntry> entries) : ILogger
  {
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
      entries.Enqueue(new LogEntry(category, logLevel, state is IEnumerable<KeyValuePair<string, object?>> pairs
        ? pairs.ToDictionary(p => p.Key, p => p.Value)
        : new Dictionary<string, object?>()));
  }
}

public sealed record LogEntry(string Category, LogLevel Level, IReadOnlyDictionary<string, object?> Properties);
