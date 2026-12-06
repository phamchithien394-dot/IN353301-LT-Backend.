using System.ComponentModel.DataAnnotations;

namespace EduHub.Api.Dtos;

/// <summary>Response DTO: the stored fields of a course.</summary>
public record CourseDto(int Id, string Title, int Capacity, decimal Fee);

/// <summary>Response DTO: a course plus the number of active (non-cancelled) registrations.</summary>
public record CourseDetailDto(int Id, string Title, int Capacity, decimal Fee, int RegisteredCount);

/// <summary>Request DTO for POST /api/courses. Data Annotations are checked before the action runs.</summary>
public class CreateCourseRequest
{
    [Required, StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = "";

    [Range(1, 500)]
    public int Capacity { get; set; }

    [Range(0, 100_000_000)]
    public decimal Fee { get; set; }
}

/// <summary>Request DTO for PUT /api/courses/{id} (full replacement of the editable fields).</summary>
public class UpdateCourseRequest
{
    [Required, StringLength(200, MinimumLength = 3)]
    public string Title { get; set; } = "";

    [Range(1, 500)]
    public int Capacity { get; set; }

    [Range(0, 100_000_000)]
    public decimal Fee { get; set; }
}

/// <summary>Response DTO for GET /api/courses/catalog: just enough for a drop-down list.</summary>
public record CatalogItemDto(int Id, string Title);
