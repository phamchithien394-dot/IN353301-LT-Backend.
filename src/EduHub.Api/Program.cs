using System.Text.Json;
using System.Text.Json.Serialization;
using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Middleware;
using EduHub.Api.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, services, lc) =>
{
    lc.MinimumLevel.Information()
      .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
      .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
      .ReadFrom.Services(services)
      .Enrich.FromLogContext()
      .Enrich.WithMachineName()
      .Enrich.WithProperty("Application", "EduHub.Api")
      .WriteTo.Console(
          outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{CorrelationId}] {Message:lj}{NewLine}{Exception}");

    if (ctx.HostingEnvironment.IsDevelopment())
    {
        lc.MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Information);
    }

    var logFilePath = ctx.Configuration["LogFile:Path"];
    if (!string.IsNullOrWhiteSpace(logFilePath))
    {
        var fullPath = Path.Combine(ctx.HostingEnvironment.ContentRootPath, logFilePath);
        var retained = ctx.Configuration.GetValue<int?>("LogFile:RetainedFiles") ?? 14;
        lc.WriteTo.File(
            new CompactJsonFormatter(),
            fullPath,
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: retained);
    }
}, preserveStaticLogger: true);

// Controllers; enums travel as camelCase strings ("pending") instead of numbers.
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

// Problem Details (RFC 9457) for 400 validation errors, 500 and empty 404/405 responses.
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddRouting(o => o.LowercaseUrls = true);   // Location: /api/courses/7, not /api/Courses/7

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // /openapi/v1.json
    app.MapScalarApiReference();      // /scalar/v1
}

// Convenience for dev and demo (docker compose): create or update the database, then add sample data.
// Both switches are off by default; real production applies migrations as a separate step.
// Skipped while "dotnet ef" runs this file at design time.
if (!EF.IsDesignTime)
{
    var migrate = app.Configuration.GetValue<bool>("Database:AutoMigrate");
    var seed = app.Configuration.GetValue<bool>("Database:Seed");
    if (migrate || seed)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (migrate) await db.Database.MigrateAsync();
        if (seed) await DbSeeder.SeedAsync(db);
    }
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseSerilogRequestLogging(o => o.Logger = app.Services.GetRequiredService<Serilog.ILogger>());
app.MapControllers();
app.MapHealthChecks("/health");
app.Run();

// Lets WebApplicationFactory<Program> in the test project reach this entry point.
public partial class Program;
