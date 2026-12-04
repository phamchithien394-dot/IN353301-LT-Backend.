using EduHub.Api.Domain;
using EduHub.Api.Dtos;

namespace EduHub.Api.Services;

public interface IRegistrationService
{
    Task<ServiceResult<IReadOnlyList<RegistrationDto>>> GetByCourseAsync(int courseId, RegistrationStatus? status);
    Task<ServiceResult<RegistrationDto>> RegisterAsync(int courseId, int memberId);
    Task<ServiceResult<RegistrationDto>> ChangeStatusAsync(int id, RegistrationStatus newStatus);
}
