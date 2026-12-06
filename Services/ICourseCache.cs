using EduHub.Api.Dtos;

namespace EduHub.Api.Services;

/// <summary>
/// Cache for course reads (cache-aside). The detail of one course lives in IMemoryCache (ch3b-T1);
/// course lists live in IDistributedCache, i.e. Redis (ch3b-T2). Services call the Remove/Invalidate methods after every write.
/// </summary>
public interface ICourseCache
{
    /// <summary>Course detail: cache hit returns the stored value, a miss runs <paramref name="load"/> and stores a non-null result.</summary>
    Task<CourseDetailDto?> GetOrLoadDetailAsync(int id, Func<Task<CourseDetailDto?>> load);

    /// <summary>Drops the cached detail of one course (call after update, delete, or a registration change).</summary>
    void RemoveDetail(int id);

    /// <summary>Course list for one (search, page, size) combination.</summary>
    Task<IReadOnlyList<CourseDetailDto>> GetOrLoadListAsync(
        string? search, int page, int size, Func<Task<IReadOnlyList<CourseDetailDto>>> load);

    /// <summary>Makes every cached list obsolete (call after any change that alters a list).</summary>
    Task InvalidateListsAsync();
}
