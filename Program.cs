using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using EduHub.Api.Caching;
using EduHub.Api.Data;
using EduHub.Api.Security;
using EduHub.Api.Weather;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.IdentityModel.Tokens;
using Polly;
using EduHub.Api.Diagnostics;
using EduHub.Api.Domain;
using EduHub.Api.FakeWeather;
using EduHub.Api.Middleware;
using EduHub.Api.Services;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);
var cfg = builder.Configuration;

// Controllers; enums travel as camelCase strings ("pending") instead of numbers.
builder.Services.AddControllers().AddJsonOptions(o =>
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)));

// Problem Details (RFC 9457) for 400 validation errors, 401/403/404 status pages and 500.
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddRouting(o => o.LowercaseUrls = true);   // Location: /api/courses/7, not /api/Courses/7

// Database. The interceptor counts SQL commands so that smoke.sh can prove a cache hit runs no SQL.
builder.Services.AddSingleton<SqlCommandCounter>();
builder.Services.AddDbContext<AppDbContext>((sp, opt) => opt
    .UseNpgsql(cfg.GetConnectionString("Default"))
    .AddInterceptors(sp.GetRequiredService<SqlCommandCounter>()));

builder.Services.AddSingleton<IClock, SystemClock>();
builder.Services.AddScoped<ICourseRepository, CourseRepository>();
builder.Services.AddScoped<ICourseService, CourseService>();
builder.Services.AddScoped<IMemberService, MemberService>();
builder.Services.AddScoped<IRegistrationService, RegistrationService>();

// ---- ch3b-T1 / T2: caching -------------------------------------------------------------------
builder.Services.AddMemoryCache();                                        // IMemoryCache in the app's RAM (given)
builder.Services.AddSingleton<ICourseCache, CourseCache>();               // singleton: it only uses singleton caches (given)
// Redis (docker compose up -d starts it on localhost:6379)
builder.Services.AddStackExchangeRedisCache(o =>
{
    o.Configuration = cfg["Redis:ConnectionString"];
    o.InstanceName = "eduhub:";
});

// ---- ch3b-T3: Output Caching -----------------------------------------------------------------
builder.Services.AddOutputCache(o =>
    o.AddPolicy(CachePolicies.Catalog, p => p
        .Expire(TimeSpan.FromSeconds(60))
        .Tag(CachePolicies.CoursesTag)
        .SetVaryByHeader("Origin")));

// ---- ch3b-T4: typed HttpClient + resilience --------------------------------------------------
var weather = cfg.GetSection("Weather");
builder.Services.AddHttpClient<WeatherClient>(client =>
    {
        client.BaseAddress = new Uri(weather["BaseUrl"]!);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("EduHub/1.0");
    })
    .AddStandardResilienceHandler(o =>
    {
        o.AttemptTimeout.Timeout = TimeSpan.FromSeconds(weather.GetValue("AttemptTimeoutSeconds", 5));
        o.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(weather.GetValue("TotalTimeoutSeconds", 20));
        o.Retry.MaxRetryAttempts = weather.GetValue("MaxRetryAttempts", 3);
        o.Retry.Delay = TimeSpan.FromMilliseconds(weather.GetValue("RetryDelayMs", 1000));
        o.Retry.BackoffType = DelayBackoffType.Exponential;
        o.Retry.UseJitter = true;
        o.Retry.DisableForUnsafeHttpMethods();
        o.CircuitBreaker.FailureRatio = 0.5;
        o.CircuitBreaker.MinimumThroughput = weather.GetValue("CircuitMinimumThroughput", 10);
        o.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(weather.GetValue("CircuitSamplingSeconds", 30));
        o.CircuitBreaker.BreakDuration = TimeSpan.FromSeconds(weather.GetValue("CircuitBreakSeconds", 5));
    });
if (builder.Environment.IsDevelopment())
    builder.Services.AddSingleton<FakeWeatherState>();         // local stand-in for the weather API (given)

// ---- ch3b-T5: Identity + JWT -----------------------------------------------------------------
builder.Services.AddIdentityCore<ApplicationUser>(o =>
    {
        o.Password.RequiredLength = 8;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>();
builder.Services.AddScoped<ITokenService, TokenService>();

var secret = cfg["Jwt:SecretKey"];
if (string.IsNullOrWhiteSpace(secret))
{
    if (!EF.IsDesignTime)
        throw new InvalidOperationException("Jwt:SecretKey is missing (set it in user secrets or an environment variable).");
    secret = new string('x', 64);   // design-time only (dotnet ef), never used to sign anything
}
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o => o.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = cfg["Jwt:Issuer"],
        ValidateAudience = true,
        ValidAudience = cfg["Jwt:Audience"],
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
        ClockSkew = TimeSpan.FromMinutes(1),
    });

// ---- ch3b-T6: authorization policies + CORS ---------------------------------------------
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AuthPolicies.AdminOnly, p => p.RequireRole(IdentitySeeder.AdminRole))
    .AddPolicy(AuthPolicies.CanDeleteCourses, p =>
        p.RequireClaim(IdentitySeeder.PermissionClaim, IdentitySeeder.CoursesDeletePermission));

var origins = cfg.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddPolicy(AuthPolicies.CorsFrontend, p => p
    .WithOrigins(origins)
    .AllowAnyHeader()
    .AllowAnyMethod()));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // /openapi/v1.json
    app.MapScalarApiReference();      // /scalar/v1
    app.MapDiagnostics();             // /api/diagnostics/cache (used by scripts/smoke.sh)
    app.MapFakeWeather();             // /fake-weather/... (local stand-in for Open-Meteo)
}

// Development convenience: create or update the database, then add sample data.
// Skipped while "dotnet ef" runs this file at design time; production applies migrations as a separate step.
if (app.Environment.IsDevelopment() && !EF.IsDesignTime)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(db);
    await IdentitySeeder.SeedAsync(scope.ServiceProvider, cfg);
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<RequestTimingMiddleware>();
app.UseCors(AuthPolicies.CorsFrontend);
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();
app.MapControllers();
app.Run();
