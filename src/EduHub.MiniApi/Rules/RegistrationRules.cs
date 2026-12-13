namespace EduHub.MiniApi.Rules;

/// <summary>
/// Pure business rules: no database, no HTTP, no cache. That is why they are easy to unit test.
/// </summary>
public static class RegistrationRules
{
    /// <summary>A course still has a seat while active registrations are below its capacity.</summary>
    public static bool HasSeat(int capacity, int activeCount) => activeCount < capacity;

    /// <summary>PATCH only accepts these two target statuses.</summary>
    public static bool IsValidTargetStatus(string? status) => status is "confirmed" or "cancelled";

    /// <summary>
    /// Allowed transitions: pending -> confirmed, pending -> cancelled, confirmed -> cancelled.
    /// A cancelled registration is final; staying in the same status is not a change.
    /// </summary>
    public static bool CanChangeStatus(string from, string to) => (from, to) switch
    {
        ("pending", "confirmed") => true,
        ("pending", "cancelled") => true,
        ("confirmed", "cancelled") => true,
        _ => false,
    };
}
