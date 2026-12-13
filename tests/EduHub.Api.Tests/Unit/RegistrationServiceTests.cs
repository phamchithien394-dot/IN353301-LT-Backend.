using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Services;
using EduHub.Api.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;

namespace EduHub.Api.Tests.Unit;

// ch3c-T3: unit tests of RegistrationService. It uses the DbContext directly, so the test gives it an InMemory
// database (TestDb.Create) and a FakeClock instead of PostgreSQL and the system clock.
public class RegistrationServiceTests : IDisposable
{
    private readonly AppDbContext _db = TestDb.Create();
    private readonly FakeClock _clock = new();
    private readonly RegistrationService _service;

    public RegistrationServiceTests()
        => _service = new RegistrationService(_db, _clock, NullLogger<RegistrationService>.Instance);

    public void Dispose() => _db.Dispose();

    private async Task<(Course course, Member member)> ArrangeAsync(int capacity = 5)
    {
        var course = new Course { Title = "Course " + Guid.NewGuid(), Capacity = capacity };
        var member = new Member { FullName = "Member", Email = Guid.NewGuid() + "@dthu.edu.vn" };
        _db.AddRange(course, member);
        await _db.SaveChangesAsync();
        return (course, member);
    }

    [Fact]
    public async Task Register_UsesTheClockForRegisteredAt()
    {
        var (course, member) = await ArrangeAsync();

        var result = await _service.RegisterAsync(course.Id, member.Id);

        Assert.Equal(ErrorKind.None, result.Error);
        Assert.Equal(RegistrationStatus.Pending, result.Value!.Status);
        Assert.Equal(_clock.UtcNow, result.Value.RegisteredAt);   // frozen time: an exact comparison is possible
    }

    [Fact]
    public async Task Register_SameMemberTwice_ReturnsConflict()
    {
        // Arrange
        var (course, member) = await ArrangeAsync();
        await _service.RegisterAsync(course.Id, member.Id);

        // Act
        var second = await _service.RegisterAsync(course.Id, member.Id);

        // Assert
        Assert.Equal(ErrorKind.Conflict, second.Error);
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending, ErrorKind.Conflict)]
    [InlineData(RegistrationStatus.Confirmed, ErrorKind.Conflict)]
    [InlineData(RegistrationStatus.Cancelled, ErrorKind.None)]
    public async Task Register_FullnessIgnoresCancelledRegistrations(
        RegistrationStatus existingStatus, ErrorKind expectedError)
    {
        // Arrange
        var (course, firstMember) = await ArrangeAsync(capacity: 1);
        var secondMember = new Member { FullName = "Second Member", Email = Guid.NewGuid() + "@dthu.edu.vn" };
        _db.Members.Add(secondMember);
        _db.Registrations.Add(new Registration
        {
            CourseId = course.Id,
            MemberId = firstMember.Id,
            Status = existingStatus,
            RegisteredAt = _clock.UtcNow,
        });
        await _db.SaveChangesAsync();

        // Act
        var result = await _service.RegisterAsync(course.Id, secondMember.Id);

        // Assert
        Assert.Equal(expectedError, result.Error);
    }

    [Fact]
    public async Task Register_UnknownCourseOrMember_ReturnsNotFound()
    {
        // Arrange
        var (course, member) = await ArrangeAsync();

        // Act
        var missingCourse = await _service.RegisterAsync(999, member.Id);
        var missingMember = await _service.RegisterAsync(course.Id, 999);

        // Assert
        Assert.Equal(ErrorKind.NotFound, missingCourse.Error);
        Assert.Equal(ErrorKind.NotFound, missingMember.Error);
    }

    [Theory]
    [InlineData(RegistrationStatus.Pending, RegistrationStatus.Confirmed, true)]
    [InlineData(RegistrationStatus.Pending, RegistrationStatus.Cancelled, true)]
    [InlineData(RegistrationStatus.Pending, RegistrationStatus.Pending, false)]
    [InlineData(RegistrationStatus.Confirmed, RegistrationStatus.Cancelled, true)]
    [InlineData(RegistrationStatus.Confirmed, RegistrationStatus.Pending, false)]
    [InlineData(RegistrationStatus.Confirmed, RegistrationStatus.Confirmed, false)]
    [InlineData(RegistrationStatus.Cancelled, RegistrationStatus.Pending, false)]
    [InlineData(RegistrationStatus.Cancelled, RegistrationStatus.Confirmed, false)]
    [InlineData(RegistrationStatus.Cancelled, RegistrationStatus.Cancelled, false)]
    public async Task ChangeStatus_OnlyAllowedTransitionsSucceed(
        RegistrationStatus from, RegistrationStatus to, bool allowed)
    {
        // Arrange
        var (course, member) = await ArrangeAsync();
        var reg = new Registration
        {
            CourseId = course.Id,
            MemberId = member.Id,
            Status = from,
            RegisteredAt = _clock.UtcNow,
        };
        _db.Registrations.Add(reg);
        await _db.SaveChangesAsync();

        // Act
        var result = await _service.ChangeStatusAsync(reg.Id, to);

        // Assert
        var stored = await _db.Registrations.FindAsync(reg.Id);
        if (allowed)
        {
            Assert.Equal(ErrorKind.None, result.Error);
            Assert.Equal(to, result.Value!.Status);
            Assert.Equal(to, stored!.Status);
        }
        else
        {
            Assert.Equal(ErrorKind.Conflict, result.Error);
            Assert.Equal(from, stored!.Status);
        }
    }
}
