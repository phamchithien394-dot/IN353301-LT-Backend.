using EduHub.Api.Domain;

namespace EduHub.Api.Data;

/// <summary>Persistence operations for the Course aggregate. The service only knows this interface.</summary>
public interface ICourseRepository
{
    /// <summary>Tracked entity for update or delete; null when not found.</summary>
    Task<Course?> GetByIdAsync(int id);

    /// <summary>Read model with the registration count; null when not found.</summary>
    Task<CourseSummary?> GetSummaryAsync(int id);

    /// <summary>All courses as (id, title), sorted by title. Used by the cached catalog endpoint.</summary>
    Task<IReadOnlyList<CatalogEntry>> GetCatalogAsync();

    Task<IReadOnlyList<CourseSummary>> SearchAsync(string? search, int page, int size);

    /// <summary>True when another course (not <paramref name="exceptId"/>) already uses the title.</summary>
    Task<bool> TitleExistsAsync(string title, int? exceptId = null);

    Task<bool> HasRegistrationsAsync(int id);

    void Add(Course course);
    void Remove(Course course);
    Task<int> SaveChangesAsync();
}

/// <summary>Read model of the catalog query.</summary>
public record CatalogEntry(int Id, string Title);
