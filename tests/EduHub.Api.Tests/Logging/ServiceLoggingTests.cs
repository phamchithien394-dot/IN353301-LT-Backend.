using EduHub.Api.Data;
using EduHub.Api.Dtos;
using EduHub.Api.Services;
using EduHub.Api.Tests.Support;
using Microsoft.Extensions.Logging;
using Moq;

namespace EduHub.Api.Tests.Logging;

// ch3c-T2 (part 2): services log with ILogger<T>, message templates, the right level, and no personal data.
public class ServiceLoggingTests
{
    private const string Email = "secret.person@dthu.edu.vn";

    [Fact]
    public async Task CreateCourse_LogsInformation_WithNamedProperties()
    {
        var repo = new Mock<ICourseRepository>();
        repo.Setup(r => r.TitleExistsAsync(It.IsAny<string>(), It.IsAny<int?>())).ReturnsAsync(false);
        var log = new ListLogger<CourseService>();

        await new CourseService(repo.Object, log).CreateAsync(
            new CreateCourseRequest { Title = "Docker 101", Capacity = 10, Fee = 0 });

        var entry = Assert.Single(log.Entries, e => e.Level == LogLevel.Information);
        // A message template with named holes, not an interpolated string: the properties exist separately.
        Assert.Contains("{Title}", entry.Template);
        Assert.Equal("Docker 101", entry.Properties["Title"]);
        Assert.True(entry.Properties.ContainsKey("CourseId"));
    }

    [Fact]
    public async Task CreateCourse_DuplicateTitle_LogsWarning()
    {
        var repo = new Mock<ICourseRepository>();
        repo.Setup(r => r.TitleExistsAsync(It.IsAny<string>(), It.IsAny<int?>())).ReturnsAsync(true);
        var log = new ListLogger<CourseService>();

        await new CourseService(repo.Object, log).CreateAsync(
            new CreateCourseRequest { Title = "Docker 101", Capacity = 10, Fee = 0 });

        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning);
        Assert.DoesNotContain(log.Entries, e => e.Level == LogLevel.Information);
    }

    [Fact]
    public async Task CreateMember_LogsTheId_NeverTheEmailOrName()
    {
        using var db = TestDb.Create();
        var log = new ListLogger<MemberService>();

        await new MemberService(db, log).CreateAsync(new CreateMemberRequest { FullName = "Secret Person", Email = Email });

        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.True(entry.Properties.ContainsKey("MemberId"));
        AssertNoPersonalData(log.Entries);
    }

    [Fact]
    public async Task CreateMember_DuplicateEmail_LogsWarning_WithoutTheEmail()
    {
        using var db = TestDb.Create();
        var log = new ListLogger<MemberService>();
        var service = new MemberService(db, log);
        await service.CreateAsync(new CreateMemberRequest { FullName = "Secret Person", Email = Email });
        log.Entries.Clear();

        var result = await service.CreateAsync(new CreateMemberRequest { FullName = "Other", Email = Email });

        Assert.Equal(ErrorKind.Conflict, result.Error);
        Assert.Contains(log.Entries, e => e.Level == LogLevel.Warning);
        AssertNoPersonalData(log.Entries);
    }

    [Fact]
    public async Task Register_FullCourse_LogsWarning_WithCounts()
    {
        using var db = TestDb.Create();
        await DbSeeder.SeedAsync(db);
        var log = new ListLogger<RegistrationService>();
        var service = new RegistrationService(db, new FakeClock(), log);
        await service.RegisterAsync(4, 1);
        await service.RegisterAsync(4, 2);   // course 4 has 2 seats
        log.Entries.Clear();

        var result = await service.RegisterAsync(4, 3);

        Assert.Equal(ErrorKind.Conflict, result.Error);
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(4, entry.Properties["CourseId"]);
    }

    private static void AssertNoPersonalData(IEnumerable<LogEntry> entries)
    {
        foreach (var e in entries)
        {
            Assert.DoesNotContain(Email, e.Message);
            Assert.DoesNotContain("Secret Person", e.Message);
            Assert.DoesNotContain(e.Properties.Values, v => v is string s && (s.Contains(Email) || s.Contains("Secret")));
        }
    }
}
