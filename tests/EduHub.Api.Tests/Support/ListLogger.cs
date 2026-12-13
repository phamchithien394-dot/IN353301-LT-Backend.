using Microsoft.Extensions.Logging;

namespace EduHub.Api.Tests.Support;

/// <summary>One captured log call: level, rendered message, message template and the named properties.</summary>
public record LogEntry(LogLevel Level, string Message, string? Template, IReadOnlyDictionary<string, object?> Properties);

/// <summary>An ILogger that keeps what was logged in a list, so a test can assert on it.</summary>
public class ListLogger<T> : ILogger<T>
{
    public List<LogEntry> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var props = new Dictionary<string, object?>();
        if (state is IEnumerable<KeyValuePair<string, object?>> pairs)
            foreach (var (key, value) in pairs) props[key] = value;
        props.TryGetValue("{OriginalFormat}", out var template);
        Entries.Add(new LogEntry(logLevel, formatter(state, exception), template as string, props));
    }
}
