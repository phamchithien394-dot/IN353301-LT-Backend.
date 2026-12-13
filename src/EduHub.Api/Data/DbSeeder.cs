using EduHub.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Api.Data;

/// <summary>Development sample data (same names as the IN4529 mock API). Runs only on an empty database.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (await db.Courses.AnyAsync()) return;

        var members = new[]
        {
            new Member { FullName = "Nguyễn Văn An",      Email = "sv1@dthu.edu.vn" },
            new Member { FullName = "Trần Thị Bích Ngọc", Email = "sv2@dthu.edu.vn" },
            new Member { FullName = "Lê Minh Khoa",       Email = "sv3@dthu.edu.vn" },
            new Member { FullName = "Phạm Thị Thu Hà",    Email = "sv4@dthu.edu.vn" },
            new Member { FullName = "Huỳnh Quốc Bảo",     Email = "sv5@dthu.edu.vn" },
        };
        var courses = new[]
        {
            new Course { Title = "Lập trình Web",                         Capacity = 40, Fee = 1_500_000m },
            new Course { Title = "Cơ sở dữ liệu",                         Capacity = 35, Fee = 1_200_000m },
            new Course { Title = "Lập trình Back End",                    Capacity = 30, Fee = 1_800_000m },
            new Course { Title = "Phát triển phần mềm hướng đối tượng",   Capacity = 2,  Fee = 2_000_000m },
        };
        db.Members.AddRange(members);
        db.Courses.AddRange(courses);

        DateTime At(int day) => new(2026, 9, day, 3, 0, 0, DateTimeKind.Utc);
        db.Registrations.AddRange(
            new Registration { Member = members[0], Course = courses[0], Status = RegistrationStatus.Confirmed, RegisteredAt = At(1) },
            new Registration { Member = members[0], Course = courses[1], Status = RegistrationStatus.Pending,   RegisteredAt = At(2) },
            new Registration { Member = members[1], Course = courses[0], Status = RegistrationStatus.Confirmed, RegisteredAt = At(2) },
            new Registration { Member = members[1], Course = courses[2], Status = RegistrationStatus.Cancelled, RegisteredAt = At(3) },
            new Registration { Member = members[2], Course = courses[1], Status = RegistrationStatus.Confirmed, RegisteredAt = At(3) },
            new Registration { Member = members[2], Course = courses[2], Status = RegistrationStatus.Pending,   RegisteredAt = At(4) },
            new Registration { Member = members[3], Course = courses[0], Status = RegistrationStatus.Pending,   RegisteredAt = At(5) });

        await db.SaveChangesAsync();
    }
}
