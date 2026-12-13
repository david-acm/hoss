using Microsoft.Extensions.Logging;

namespace Hoss.Tests.Telemetry;

/// <summary>Keeps every structured log entry (level + named properties) written through it.</summary>
public sealed class RecordingLogger<T> : ILogger<T>
{
  public List<(LogLevel Level, IReadOnlyDictionary<string, object?> Properties)> Entries { get; } = [];

  public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

  public bool IsEnabled(LogLevel logLevel) => true;

  public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
    Entries.Add((logLevel, state is IEnumerable<KeyValuePair<string, object?>> pairs
      ? pairs.ToDictionary(p => p.Key, p => p.Value)
      : new Dictionary<string, object?>()));
}
