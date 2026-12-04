using EduHub.Api.Dtos;

namespace EduHub.Api.Services;

public interface ICourseService
{
    Task<IReadOnlyList<CourseDetailDto>> GetAllAsync(string? search, int page, int size);
    Task<CourseDetailDto?> GetAsync(int id);
    Task<ServiceResult<CourseDto>> CreateAsync(CreateCourseRequest request);
    Task<ServiceResult<CourseDto>> UpdateAsync(int id, UpdateCourseRequest request);
    Task<ServiceResult<bool>> DeleteAsync(int id);
}
