using EduHub.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Serilog.Core;

namespace EduHub.Api.Tests.Support;

/// <summary>
/// Starts the whole API inside the test process. PostgreSQL is replaced by the EF Core InMemory provider,
/// the file sink is switched off and a CapturingSink records every log event.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = Guid.NewGuid().ToString();

    public CapturingSink Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" is neither Development nor Production: no Scalar, and Program.cs does not migrate or seed.
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?> { ["LogFile:Path"] = "" }));

        builder.ConfigureServices(services =>
        {
            // EF Core 9+: remove BOTH registrations, otherwise Npgsql stays configured and every request returns 500.
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));

            services.AddSingleton<ILogEventSink>(Logs);   // picked up by ReadFrom.Services(...) in Program.cs
        });
    }

    /// <summary>Loads the same sample data as the Development seeder (courses 1-4, members 1-5).</summary>
    public async Task SeedAsync()
    {
        using var scope = Services.CreateScope();
        await DbSeeder.SeedAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }
}
