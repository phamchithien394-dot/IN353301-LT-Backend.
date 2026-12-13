using System.Collections.Concurrent;
using EduHub.MiniApi;
using EduHub.MiniApi.Data;

namespace EduHub.MiniApi.Tests.Support;

/// <summary>
/// In-memory stand-in for PostgreSQL, loaded with the same sample data as sql/02-seed.sql.
/// CoursesQueryCount tells a test how many times the "database" was really queried.
/// </summary>
public sealed class FakeEduHubRepository : IEduHubRepository
{
    private readonly Dictionary<int, (string Title, int Capacity)> _courses = new()
    {
        [1] = ("Lập trình Web", 40),
        [2] = ("Cơ sở dữ liệu", 35),
        [3] = ("Lập trình Back End", 30),
        [4] = ("Phát triển phần mềm hướng đối tượng", 2),
    };
    private readonly HashSet<int> _members = [1, 2, 3, 4, 5];
    private readonly ConcurrentDictionary<int, RegistrationDto> _registrations = new();
    private int _nextId;
    private int _coursesQueryCount;

    public FakeEduHubRepository()
    {
        foreach (var (m, c, s) in new[]
                 {
                     (1, 1, "confirmed"), (1, 2, "pending"), (2, 1, "confirmed"), (2, 3, "cancelled"),
                     (3, 2, "confirmed"), (3, 3, "pending"), (4, 1, "pending"),
                 })
            Add(m, c, s);
    }

    public int CoursesQueryCount => _coursesQueryCount;

    public Task<IReadOnlyList<CourseDto>> GetCoursesAsync(CancellationToken ct = default)
    {
        Interlocked.Increment(ref _coursesQueryCount);
        IReadOnlyList<CourseDto> list = _courses
            .OrderBy(c => c.Key)
            .Select(c => new CourseDto(c.Key, c.Value.Title, c.Value.Capacity, Active(c.Key)))
            .ToList();
        return Task.FromResult(list);
    }

    public Task<CourseSeats?> GetSeatsAsync(int courseId, CancellationToken ct = default) =>
        Task.FromResult(_courses.TryGetValue(courseId, out var c) ? new CourseSeats(c.Capacity, Active(courseId)) : null);

    public Task<bool> MemberExistsAsync(int memberId, CancellationToken ct = default) =>
        Task.FromResult(_members.Contains(memberId));

    public Task<RegistrationDto?> GetRegistrationAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(_registrations.TryGetValue(id, out var r) ? r : null);

    public Task<RegistrationDto?> CreateRegistrationAsync(int memberId, int courseId, CancellationToken ct = default)
    {
        lock (_registrations)
        {
            if (_registrations.Values.Any(r => r.MemberId == memberId && r.CourseId == courseId))
                return Task.FromResult<RegistrationDto?>(null);          // behaves like the UNIQUE constraint
            return Task.FromResult<RegistrationDto?>(Add(memberId, courseId, "pending"));
        }
    }

    public Task UpdateStatusAsync(int id, string status, CancellationToken ct = default)
    {
        _registrations[id] = _registrations[id] with { Status = status };
        return Task.CompletedTask;
    }

    private int Active(int courseId) =>
        _registrations.Values.Count(r => r.CourseId == courseId && r.Status != "cancelled");

    private RegistrationDto Add(int memberId, int courseId, string status)
    {
        var reg = new RegistrationDto(Interlocked.Increment(ref _nextId), memberId, courseId, status);
        _registrations[reg.Id] = reg;
        return reg;
    }
}
