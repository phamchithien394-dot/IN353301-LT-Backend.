using EduHub.Api.Data;
using EduHub.Api.Dtos;
using EduHub.Api.Mapping;

namespace EduHub.Api.Services;

public class CourseService : ICourseService
{
    private readonly ICourseRepository _courses;
    private readonly ICourseCache _cache;

    public CourseService(ICourseRepository courses, ICourseCache cache)
    {
        _courses = courses;
        _cache = cache;
    }

    public async Task<IReadOnlyList<CourseDetailDto>> GetAllAsync(string? search, int page, int size)
    {
        // Redis (ch3b-T2): on a hit the database is not touched.
        return await _cache.GetOrLoadListAsync(search, page, size, async () =>
        {
            var rows = await _courses.SearchAsync(search, page, size);
            return (IReadOnlyList<CourseDetailDto>)rows.Select(r => r.ToDto()).ToList();
        });
    }

    // IMemoryCache (ch3b-T1): on a hit the database is not touched.
    public Task<CourseDetailDto?> GetAsync(int id)
        => _cache.GetOrLoadDetailAsync(id, async () => (await _courses.GetSummaryAsync(id))?.ToDto());

    public async Task<IReadOnlyList<CatalogItemDto>> GetCatalogAsync()
        => (await _courses.GetCatalogAsync()).Select(c => new CatalogItemDto(c.Id, c.Title)).ToList();

    public async Task<ServiceResult<CourseDto>> CreateAsync(CreateCourseRequest request)
    {
        var title = request.Title.Trim();
        if (await _courses.TitleExistsAsync(title))
            return ServiceResult<CourseDto>.Conflict($"A course titled '{title}' already exists.");

        var entity = request.ToEntity();
        _courses.Add(entity);
        await _courses.SaveChangesAsync();   // the database assigns the Id here
        await _cache.InvalidateListsAsync(); // write first, then drop the stale copies
        return ServiceResult<CourseDto>.Ok(entity.ToDto());
    }

    public async Task<ServiceResult<CourseDto>> UpdateAsync(int id, UpdateCourseRequest request)
    {
        var entity = await _courses.GetByIdAsync(id);
        if (entity is null)
            return ServiceResult<CourseDto>.NotFound($"Course {id} does not exist.");

        var title = request.Title.Trim();
        if (await _courses.TitleExistsAsync(title, exceptId: id))
            return ServiceResult<CourseDto>.Conflict($"A course titled '{title}' already exists.");

        request.ApplyTo(entity);             // the change tracker notices the modified fields
        await _courses.SaveChangesAsync();
        _cache.RemoveDetail(id);
        await _cache.InvalidateListsAsync();
        return ServiceResult<CourseDto>.Ok(entity.ToDto());
    }

    public async Task<ServiceResult<bool>> DeleteAsync(int id)
    {
        var entity = await _courses.GetByIdAsync(id);
        if (entity is null)
            return ServiceResult<bool>.NotFound($"Course {id} does not exist.");
        if (await _courses.HasRegistrationsAsync(id))
            return ServiceResult<bool>.Conflict($"Course {id} still has registrations and cannot be deleted.");

        _courses.Remove(entity);
        await _courses.SaveChangesAsync();
        _cache.RemoveDetail(id);
        await _cache.InvalidateListsAsync();
        return ServiceResult<bool>.Ok(true);
    }
}
