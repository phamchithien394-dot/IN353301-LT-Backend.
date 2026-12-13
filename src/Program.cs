using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("Missing ConnectionStrings:Default");
builder.Services.AddNpgsqlDataSource(connectionString);
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// GET /api/v1/courses/{courseId}/registrations
app.MapGet("/api/v1/courses/{courseId:int}/registrations", async (int courseId, NpgsqlDataSource db, HttpContext httpContext) =>
{
    await using var conn = await db.OpenConnectionAsync();

    await using (var checkCmd = new NpgsqlCommand("SELECT 1 FROM courses WHERE id = @courseId", conn))
    {
        checkCmd.Parameters.AddWithValue("courseId", courseId);
        var exists = await checkCmd.ExecuteScalarAsync();
        if (exists is null)
        {
            return Results.Problem(
                type: "https://httpstatuses.io/404",
                title: "Không tìm thấy khoá học",
                detail: $"Khoá học {courseId} không tồn tại.",
                statusCode: StatusCodes.Status404NotFound,
                instance: httpContext.Request.Path);
        }
    }

    const string sql = """
        SELECT r.id, r.member_id, m.full_name, m.email, r.course_id, r.status
        FROM registrations r
        JOIN members m ON m.id = r.member_id
        WHERE r.course_id = @courseId
        ORDER BY r.id
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("courseId", courseId);

    var registrations = new List<CourseRegistrationItem>();
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        registrations.Add(new CourseRegistrationItem(
            Id: reader.GetInt32(0),
            MemberId: reader.GetInt32(1),
            FullName: reader.GetString(2),
            Email: reader.GetString(3),
            CourseId: reader.GetInt32(4),
            Status: reader.GetString(5)));
    }

    return Results.Ok(registrations);
});

// GET /api/v1/registrations/{id}
app.MapGet("/api/v1/registrations/{id:int}", async (int id, NpgsqlDataSource db, HttpContext httpContext) =>
{
    await using var conn = await db.OpenConnectionAsync();

    const string sql = """
        SELECT id, member_id, course_id, status
        FROM registrations
        WHERE id = @id
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("id", id);

    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        return Results.Problem(
            type: "https://httpstatuses.io/404",
            title: "Không tìm thấy đăng ký",
            detail: $"Đăng ký {id} không tồn tại.",
            statusCode: StatusCodes.Status404NotFound,
            instance: httpContext.Request.Path);
    }

    var item = new RegistrationResponse(
        Id: reader.GetInt32(0),
        MemberId: reader.GetInt32(1),
        CourseId: reader.GetInt32(2),
        Status: reader.GetString(3));

    return Results.Ok(item);
});

// POST /api/v1/courses/{courseId}/registrations
app.MapPost("/api/v1/courses/{courseId:int}/registrations", async (
    int courseId,
    CreateRegistrationRequest request,
    NpgsqlDataSource db,
    HttpContext httpContext) =>
{
    if (request.MemberId <= 0)
    {
        return Results.Problem(
            type: "https://httpstatuses.io/400",
            title: "Dữ liệu không hợp lệ",
            detail: "memberId phải là số nguyên dương.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path);
    }

    await using var conn = await db.OpenConnectionAsync();

    const string sql = """
        INSERT INTO registrations (member_id, course_id)
        VALUES (@memberId, @courseId)
        RETURNING id, member_id, course_id, status
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("memberId", request.MemberId);
    cmd.Parameters.AddWithValue("courseId", courseId);

    try
    {
        await using var reader = await cmd.ExecuteReaderAsync();
        await reader.ReadAsync();

        var created = new RegistrationResponse(
            Id: reader.GetInt32(0),
            MemberId: reader.GetInt32(1),
            CourseId: reader.GetInt32(2),
            Status: reader.GetString(3));

        return Results.Created($"/api/v1/registrations/{created.Id}", created);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
    {
        return Results.Problem(
            type: "https://httpstatuses.io/409",
            title: "Đăng ký đã tồn tại",
            detail: $"Thành viên {request.MemberId} đã đăng ký khoá học {courseId} trước đó.",
            statusCode: StatusCodes.Status409Conflict,
            instance: httpContext.Request.Path);
    }
    catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
    {
        return Results.Problem(
            type: "https://httpstatuses.io/404",
            title: "Không tìm thấy tài nguyên",
            detail: $"Không tìm thấy khoá học {courseId} hoặc thành viên {request.MemberId}.",
            statusCode: StatusCodes.Status404NotFound,
            instance: httpContext.Request.Path);
    }
});

// PATCH /api/v1/registrations/{id}
app.MapPatch("/api/v1/registrations/{id:int}", async (
    int id,
    UpdateRegistrationStatusRequest request,
    NpgsqlDataSource db,
    HttpContext httpContext) =>
{
    var normalizedStatus = request.Status?.Trim().ToLowerInvariant();
    if (normalizedStatus is not ("confirmed" or "cancelled"))
    {
        return Results.Problem(
            type: "https://httpstatuses.io/400",
            title: "Trạng thái không hợp lệ",
            detail: "status chỉ chấp nhận 'confirmed' hoặc 'cancelled'.",
            statusCode: StatusCodes.Status400BadRequest,
            instance: httpContext.Request.Path);
    }

    await using var conn = await db.OpenConnectionAsync();

    const string sql = """
        UPDATE registrations
        SET status = @status
        WHERE id = @id
        RETURNING id, member_id, course_id, status
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("id", id);
    cmd.Parameters.AddWithValue("status", normalizedStatus);

    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        return Results.Problem(
            type: "https://httpstatuses.io/404",
            title: "Không tìm thấy đăng ký",
            detail: $"Đăng ký {id} không tồn tại.",
            statusCode: StatusCodes.Status404NotFound,
            instance: httpContext.Request.Path);
    }

    var updated = new RegistrationResponse(
        Id: reader.GetInt32(0),
        MemberId: reader.GetInt32(1),
        CourseId: reader.GetInt32(2),
        Status: reader.GetString(3));

    return Results.Ok(updated);
});

app.Run();

record CourseRegistrationItem(int Id, int MemberId, string FullName, string Email, int CourseId, string Status);
record RegistrationResponse(int Id, int MemberId, int CourseId, string Status);
record CreateRegistrationRequest(int MemberId);
record UpdateRegistrationStatusRequest(string? Status);
