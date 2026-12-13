using EduHub.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace EduHub.Api.Tests.Support;

/// <summary>A fresh, empty EF Core InMemory database per call, so tests never share data.</summary>
public static class TestDb
{
    public static AppDbContext Create()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new AppDbContext(options);
    }
}
