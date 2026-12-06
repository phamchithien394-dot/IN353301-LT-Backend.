namespace EduHub.Api.Domain;

/// <summary>Abstraction over the system clock so that tests can freeze time.</summary>
public interface IClock
{
    DateTime UtcNow { get; }
}

public class SystemClock : IClock
{
    public DateTime UtcNow => DateTime.UtcNow;
}
