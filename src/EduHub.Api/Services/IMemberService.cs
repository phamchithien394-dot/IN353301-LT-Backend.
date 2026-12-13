using EduHub.Api.Dtos;

namespace EduHub.Api.Services;

public interface IMemberService
{
    Task<IReadOnlyList<MemberDto>> GetAllAsync(int page, int size);
    Task<MemberDto?> GetAsync(int id);
    Task<ServiceResult<MemberDto>> CreateAsync(CreateMemberRequest request);
}
