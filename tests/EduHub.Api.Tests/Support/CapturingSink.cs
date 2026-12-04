using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace EduHub.Api.Tests.Support;

/// <summary>A Serilog sink that keeps every event in memory (registered by ApiFactory).</summary>
public class CapturingSink : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public IReadOnlyList<LogEvent> Events => _events.ToArray();
    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    /// <summary>
    /// Waits until an event matching <paramref name="match"/> arrives (or the timeout passes). The request summary
    /// event is written after the response has been sent, so the client can get its answer slightly earlier.
    /// </summary>
    public async Task<LogEvent?> WaitForAsync(Func<LogEvent, bool> match, int timeoutMs = 3000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (true)
        {
            var found = Events.LastOrDefault(match);
            if (found is not null || DateTime.UtcNow > until) return found;
            await Task.Delay(20);
        }
    }

    /// <summary>The value of a scalar property as a string, or null when the event does not have it.</summary>
    public static string? Prop(LogEvent e, string name)
        => e.Properties.TryGetValue(name, out var v) && v is ScalarValue { Value: { } raw }
            ? Convert.ToString(raw, System.Globalization.CultureInfo.InvariantCulture)   // a string stays unquoted
            : null;
}
