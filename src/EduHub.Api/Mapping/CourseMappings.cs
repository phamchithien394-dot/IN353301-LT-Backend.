using EduHub.Api.Data;
using EduHub.Api.Domain;
using EduHub.Api.Dtos;

namespace EduHub.Api.Mapping;

/// <summary>Entity and DTO conversions for courses (manual mapping, see section 3.9).</summary>
public static class CourseMappings
{
    public static Course ToEntity(this CreateCourseRequest r) =>
        new() { Title = r.Title.Trim(), Capacity = r.Capacity, Fee = r.Fee };

    public static void ApplyTo(this UpdateCourseRequest r, Course entity)
    {
        entity.Title = r.Title.Trim();
        entity.Capacity = r.Capacity;
        entity.Fee = r.Fee;
    }

    public static CourseDto ToDto(this Course c) => new(c.Id, c.Title, c.Capacity, c.Fee);

    public static CourseDetailDto ToDto(this CourseSummary s) =>
        new(s.Id, s.Title, s.Capacity, s.Fee, s.RegisteredCount);
}
