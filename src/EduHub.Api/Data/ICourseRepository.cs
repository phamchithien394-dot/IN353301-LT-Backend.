using EduHub.Api.Domain;

namespace EduHub.Api.Data;

/// <summary>Persistence operations for the Course aggregate. The service only knows this interface.</summary>
public interface ICourseRepository
{
    /// <summary>Tracked entity for update or delete; null when not found.</summary>
    Task<Course?> GetByIdAsync(int id);

    /// <summary>Read model with the registration count; null when not found.</summary>
    Task<CourseSummary?> GetSummaryAsync(int id);

    Task<IReadOnlyList<CourseSummary>> SearchAsync(string? search, int page, int size);

    /// <summary>True when another course (not <paramref name="exceptId"/>) already uses the title.</summary>
    Task<bool> TitleExistsAsync(string title, int? exceptId = null);

    Task<bool> HasRegistrationsAsync(int id);

    void Add(Course course);
    void Remove(Course course);
    Task<int> SaveChangesAsync();
}
