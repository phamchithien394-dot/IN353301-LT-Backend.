using EduHub.Api.Domain;

namespace EduHub.Api.Tests.Support;

/// <summary>A clock frozen at a fixed instant, so tests can assert exact timestamps.</summary>
public class FakeClock : IClock
{
    public FakeClock(DateTime? now = null) => UtcNow = now ?? new DateTime(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc);
    public DateTime UtcNow { get; set; }
}
