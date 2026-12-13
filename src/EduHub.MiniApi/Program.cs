using System.Globalization;
using System.Threading.RateLimiting;
using EduHub.MiniApi;
using EduHub.MiniApi.Caching;
using EduHub.MiniApi.Data;
using EduHub.MiniApi.Rules;
using Microsoft.AspNetCore.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// ---- Database (given) ---------------------------------------------------------------------------
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Default");
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddScoped<IEduHubRepository, NpgsqlEduHubRepository>();

// ---- Cache (Redis) ------------------------------------------------------------------------------
builder.Services.AddStackExchangeRedisCache(o =>
{
    o.Configuration = builder.Configuration.GetConnectionString("Redis");
    o.InstanceName = "eduhub:";
});
builder.Services.AddScoped<CourseService>();

// ---- CORS ---------------------------------------------------------------------------------------
const string CorsPolicy = "EduHubFrontend";
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicy, policy => policy
        .WithOrigins("http://localhost:5173")
        .WithMethods("GET", "POST", "PATCH")
        .WithHeaders("Content-Type")
        .WithExposedHeaders("X-Cache"));
});

// ---- Rate Limiting ------------------------------------------------------------------------------
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("writes", limiter =>
    {
        limiter.PermitLimit = 5;
        limiter.Window = TimeSpan.FromSeconds(60);
        limiter.QueueLimit = 0;
    });
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        var problem = Results.Problem(
            title: "Too Many Requests",
            detail: "Rate limit exceeded for write endpoints (5 requests per 60 seconds). Please try again later.",
            statusCode: StatusCodes.Status429TooManyRequests,
            type: "https://tools.ietf.org/html/rfc6585#section-4");
        await problem.ExecuteAsync(context.HttpContext);
    };
});

builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(CorsPolicy);
app.UseRateLimiter();

var api = app.MapGroup("/api/v1");

// GET /api/v1/courses  ->  200 + header X-Cache: HIT | MISS
api.MapGet("/courses", async (CourseService courses, HttpContext http, CancellationToken ct) =>
{
    var result = await courses.GetCoursesAsync(ct);
    http.Response.Headers["X-Cache"] = result.FromCache ? "HIT" : "MISS";
    return Results.Ok(result.Courses);
});

// POST /api/v1/courses/{courseId}/registrations  ->  201 | 400 | 404 | 409 | 429
api.MapPost("/courses/{courseId:int}/registrations", async (int courseId, CreateRegistrationRequest body,
    IEduHubRepository repo, CourseService courses, CancellationToken ct) =>
{
    if (body.MemberId <= 0)
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["memberId"] = ["memberId must be a positive integer."],
        });

    var seats = await repo.GetSeatsAsync(courseId, ct);
    if (seats is null)
        return NotFound($"Course {courseId} does not exist.");
    if (!await repo.MemberExistsAsync(body.MemberId, ct))
        return NotFound($"Member {body.MemberId} does not exist.");
    if (!RegistrationRules.HasSeat(seats.Capacity, seats.Active))
        return Conflict("Course is full", $"Course {courseId} has no seats left.");

    var created = await repo.CreateRegistrationAsync(body.MemberId, courseId, ct);
    if (created is null)
        return Conflict("Duplicate registration",
            $"Member {body.MemberId} has already registered for course {courseId}.");

    await courses.InvalidateAsync(ct);
    return Results.Created($"/api/v1/registrations/{created.Id}", created);
}).RequireRateLimiting("writes");

// PATCH /api/v1/registrations/{id}  body {"status":"confirmed"|"cancelled"}  ->  200 | 400 | 404 | 409 | 429
api.MapPatch("/registrations/{id:int}", async (int id, UpdateStatusRequest body,
    IEduHubRepository repo, CourseService courses, CancellationToken ct) =>
{
    if (!RegistrationRules.IsValidTargetStatus(body.Status))
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["status"] = ["status must be 'confirmed' or 'cancelled'."],
        });

    var current = await repo.GetRegistrationAsync(id, ct);
    if (current is null)
        return NotFound($"Registration {id} does not exist.");
    if (!RegistrationRules.CanChangeStatus(current.Status, body.Status!))
        return Conflict("Invalid status change", $"Registration {id} cannot change from '{current.Status}' to '{body.Status}'.");

    await repo.UpdateStatusAsync(id, body.Status!, ct);
    await courses.InvalidateAsync(ct);
    return Results.Ok(current with { Status = body.Status! });
}).RequireRateLimiting("writes");

app.Run();

static IResult NotFound(string detail) =>
    Results.Problem(title: "Not Found", detail: detail, statusCode: StatusCodes.Status404NotFound,
        type: "https://tools.ietf.org/html/rfc9110#section-15.5.5");

static IResult Conflict(string title, string detail) =>
    Results.Problem(title: title, detail: detail, statusCode: StatusCodes.Status409Conflict,
        type: "https://tools.ietf.org/html/rfc9110#section-15.5.10");

// Lets the test project use WebApplicationFactory<Program>.
public partial class Program { }
