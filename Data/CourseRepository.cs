using EduHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Api.Data;

public class CourseRepository : ICourseRepository
{
    private readonly AppDbContext _db;
    public CourseRepository(AppDbContext db) => _db = db;

    public Task<Course?> GetByIdAsync(int id)
        => _db.Courses.FirstOrDefaultAsync(c => c.Id == id);

    public Task<CourseSummary?> GetSummaryAsync(int id)
        => _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CourseSummary(c.Id, c.Title, c.Capacity, c.Fee,
                c.Registrations.Count(r => r.Status != RegistrationStatus.Cancelled)))
            .FirstOrDefaultAsync();

    public async Task<IReadOnlyList<CourseSummary>> SearchAsync(string? search, int page, int size)
    {
        var query = _db.Courses.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(c => EF.Functions.ILike(c.Title, pattern));
        }

        // One SQL statement: the registration count is a correlated subquery, not a query per course (no N+1).
        return await query
            .OrderBy(c => c.Title)
            .Skip((page - 1) * size).Take(size)
            .Select(c => new CourseSummary(c.Id, c.Title, c.Capacity, c.Fee,
                c.Registrations.Count(r => r.Status != RegistrationStatus.Cancelled)))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<CatalogEntry>> GetCatalogAsync()
        => await _db.Courses.AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new CatalogEntry(c.Id, c.Title))
            .ToListAsync();

    public Task<bool> TitleExistsAsync(string title, int? exceptId = null)
        => _db.Courses.AnyAsync(c => c.Title == title && (exceptId == null || c.Id != exceptId));

    public Task<bool> HasRegistrationsAsync(int id)
        => _db.Registrations.AnyAsync(r => r.CourseId == id);

    public void Add(Course course) => _db.Courses.Add(course);
    public void Remove(Course course) => _db.Courses.Remove(course);
    public Task<int> SaveChangesAsync() => _db.SaveChangesAsync();
}
