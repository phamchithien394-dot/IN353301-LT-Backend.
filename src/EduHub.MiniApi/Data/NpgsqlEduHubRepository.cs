using Npgsql;

namespace EduHub.MiniApi.Data;

/// <summary>PostgreSQL implementation (same schema as BT02). Every query is parameterised.</summary>
public sealed class NpgsqlEduHubRepository(NpgsqlDataSource db) : IEduHubRepository
{
    public async Task<IReadOnlyList<CourseDto>> GetCoursesAsync(CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("""
            SELECT c.id, c.title, c.capacity, COUNT(r.id)::int AS registered
            FROM courses c
            LEFT JOIN registrations r ON r.course_id = c.id AND r.status <> 'cancelled'
            GROUP BY c.id, c.title, c.capacity
            ORDER BY c.id
            """);
        var list = new List<CourseDto>();
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            list.Add(new CourseDto(reader.GetInt32(0), reader.GetString(1), reader.GetInt32(2), reader.GetInt32(3)));
        return list;
    }

    public async Task<CourseSeats?> GetSeatsAsync(int courseId, CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("""
            SELECT c.capacity, COUNT(r.id)::int
            FROM courses c
            LEFT JOIN registrations r ON r.course_id = c.id AND r.status <> 'cancelled'
            WHERE c.id = @courseId
            GROUP BY c.id, c.capacity
            """);
        cmd.Parameters.AddWithValue("courseId", courseId);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? new CourseSeats(reader.GetInt32(0), reader.GetInt32(1)) : null;
    }

    public async Task<bool> MemberExistsAsync(int memberId, CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("SELECT EXISTS (SELECT 1 FROM members WHERE id = @id)");
        cmd.Parameters.AddWithValue("id", memberId);
        return (bool)(await cmd.ExecuteScalarAsync(ct))!;
    }

    public async Task<RegistrationDto?> GetRegistrationAsync(int id, CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand(
            "SELECT id, member_id, course_id, status FROM registrations WHERE id = @id");
        cmd.Parameters.AddWithValue("id", id);
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct)
            ? new RegistrationDto(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetString(3))
            : null;
    }

    public async Task<RegistrationDto?> CreateRegistrationAsync(int memberId, int courseId, CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("""
            INSERT INTO registrations (member_id, course_id)
            VALUES (@memberId, @courseId)
            RETURNING id, status
            """);
        cmd.Parameters.AddWithValue("memberId", memberId);
        cmd.Parameters.AddWithValue("courseId", courseId);
        try
        {
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            await reader.ReadAsync(ct);
            return new RegistrationDto(reader.GetInt32(0), memberId, courseId, reader.GetString(1));
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            // UNIQUE (member_id, course_id) is the single source of truth for duplicates.
            return null;
        }
    }

    public async Task UpdateStatusAsync(int id, string status, CancellationToken ct = default)
    {
        await using var cmd = db.CreateCommand("UPDATE registrations SET status = @status WHERE id = @id");
        cmd.Parameters.AddWithValue("status", status);
        cmd.Parameters.AddWithValue("id", id);
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
