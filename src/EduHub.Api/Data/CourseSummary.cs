namespace EduHub.Api.Data;

/// <summary>Read model returned by course queries: a course with its active registration count.</summary>
public record CourseSummary(int Id, string Title, int Capacity, decimal Fee, int RegisteredCount);
