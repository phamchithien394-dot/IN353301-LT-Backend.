using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Dtos;
using EduHub.Api.Mapping;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EduHub.Api.Services;

public class RegistrationService : IRegistrationService
{
    private readonly AppDbContext _db;
    private readonly IClock _clock;
    private readonly ILogger<RegistrationService> _log;

    public RegistrationService(AppDbContext db, IClock clock, ILogger<RegistrationService> log)
    {
        _db = db;
        _clock = clock;
        _log = log;
    }

    public async Task<ServiceResult<IReadOnlyList<RegistrationDto>>> GetByCourseAsync(
        int courseId, RegistrationStatus? status)
    {
        if (!await _db.Courses.AnyAsync(c => c.Id == courseId))
            return ServiceResult<IReadOnlyList<RegistrationDto>>.NotFound($"Course {courseId} does not exist.");

        // Select only the columns of the DTO (member name comes from a JOIN), nothing is tracked.
        IReadOnlyList<RegistrationDto> list = await _db.Registrations
            .AsNoTracking()
            .Where(r => r.CourseId == courseId && (status == null || r.Status == status))
            .OrderBy(r => r.Id)
            .Select(r => new RegistrationDto(r.Id, r.MemberId, r.Member.FullName, r.CourseId, r.Status, r.RegisteredAt))
            .ToListAsync();
        return ServiceResult<IReadOnlyList<RegistrationDto>>.Ok(list);
    }

    public async Task<ServiceResult<RegistrationDto>> RegisterAsync(int courseId, int memberId)
    {
        // Include: we need the registrations to check duplicates and remaining seats.
        var course = await _db.Courses
            .Include(c => c.Registrations)
            .FirstOrDefaultAsync(c => c.Id == courseId);
        if (course is null)
        {
            _log.LogWarning("Registration rejected: course {CourseId} not found", courseId);
            return ServiceResult<RegistrationDto>.NotFound($"Course {courseId} does not exist.");
        }

        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == memberId);
        if (member is null)
        {
            _log.LogWarning("Registration rejected: member {MemberId} not found", memberId);
            return ServiceResult<RegistrationDto>.NotFound($"Member {memberId} does not exist.");
        }

        if (course.Registrations.Any(r => r.MemberId == memberId))
        {
            _log.LogWarning("Registration rejected: member {MemberId} already registered for course {CourseId}",
                memberId, courseId);
            return ServiceResult<RegistrationDto>.Conflict(
                $"Member {memberId} has already registered for course {courseId}.");
        }

        var active = course.Registrations.Count(r => r.Status != RegistrationStatus.Cancelled);
        if (active >= course.Capacity)
        {
            _log.LogWarning("Registration rejected: course {CourseId} is full ({Active}/{Capacity})",
                courseId, active, course.Capacity);
            return ServiceResult<RegistrationDto>.Conflict($"Course {courseId} is full ({course.Capacity} seats).");
        }

        var registration = new Registration
        {
            Member = member,
            CourseId = courseId,
            Status = RegistrationStatus.Pending,
            RegisteredAt = _clock.UtcNow,
        };
        _db.Registrations.Add(registration);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Two concurrent requests passed the check above; the unique index has the last word.
            _log.LogWarning(ex, "Registration rejected due to unique constraint: member {MemberId} already registered for course {CourseId}",
                memberId, courseId);
            return ServiceResult<RegistrationDto>.Conflict(
                $"Member {memberId} has already registered for course {courseId}.");
        }

        _log.LogInformation("Member {MemberId} registered for course {CourseId} as registration {RegistrationId}",
            memberId, courseId, registration.Id);
        return ServiceResult<RegistrationDto>.Ok(registration.ToDto());
    }

    public async Task<ServiceResult<RegistrationDto>> ChangeStatusAsync(int id, RegistrationStatus newStatus)
    {
        var registration = await _db.Registrations
            .Include(r => r.Member)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (registration is null)
        {
            _log.LogWarning("Status change rejected: registration {RegistrationId} not found", id);
            return ServiceResult<RegistrationDto>.NotFound($"Registration {id} does not exist.");
        }

        var from = registration.Status;

        // Allowed: pending -> confirmed, pending -> cancelled, confirmed -> cancelled.
        var allowed = (from, newStatus) is
            (RegistrationStatus.Pending, RegistrationStatus.Confirmed) or
            (RegistrationStatus.Pending, RegistrationStatus.Cancelled) or
            (RegistrationStatus.Confirmed, RegistrationStatus.Cancelled);
        if (!allowed)
        {
            _log.LogWarning("Status change rejected for registration {RegistrationId}: cannot change from {From} to {To}",
                id, from, newStatus);
            return ServiceResult<RegistrationDto>.Conflict(
                $"Cannot change a {from.ToString().ToLowerInvariant()} registration to {newStatus.ToString().ToLowerInvariant()}.");
        }

        registration.Status = newStatus;
        await _db.SaveChangesAsync();
        _log.LogInformation("Registration {RegistrationId} changed from {From} to {To}", id, from, newStatus);
        return ServiceResult<RegistrationDto>.Ok(registration.ToDto());
    }
}
