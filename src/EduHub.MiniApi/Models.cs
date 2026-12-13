namespace EduHub.MiniApi;

/// <summary>One course in GET /api/v1/courses. Registered = registrations that are not cancelled.</summary>
public record CourseDto(int Id, string Title, int Capacity, int Registered);

/// <summary>Capacity and active (non-cancelled) registrations of one course.</summary>
public record CourseSeats(int Capacity, int Active);

public record RegistrationDto(int Id, int MemberId, int CourseId, string Status);

public record CreateRegistrationRequest(int MemberId);

public record UpdateStatusRequest(string? Status);
