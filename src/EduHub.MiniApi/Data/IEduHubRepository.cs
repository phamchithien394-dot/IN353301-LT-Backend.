namespace EduHub.MiniApi.Data;

/// <summary>
/// Everything the endpoints need from PostgreSQL. Endpoints and CourseService depend on this interface,
/// so tests can pass a fake (or a Moq mock) instead of a real database.
/// </summary>
public interface IEduHubRepository
{
    /// <summary>All courses with the number of registrations that are not cancelled.</summary>
    Task<IReadOnlyList<CourseDto>> GetCoursesAsync(CancellationToken ct = default);

    /// <summary>Capacity and active registrations of one course, or null when the course does not exist.</summary>
    Task<CourseSeats?> GetSeatsAsync(int courseId, CancellationToken ct = default);

    Task<bool> MemberExistsAsync(int memberId, CancellationToken ct = default);

    Task<RegistrationDto?> GetRegistrationAsync(int id, CancellationToken ct = default);

    /// <summary>Inserts a pending registration; returns null when the member already registered for the course.</summary>
    Task<RegistrationDto?> CreateRegistrationAsync(int memberId, int courseId, CancellationToken ct = default);

    Task UpdateStatusAsync(int id, string status, CancellationToken ct = default);
}
