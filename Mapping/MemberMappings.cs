using EduHub.Api.Domain;
using EduHub.Api.Dtos;

namespace EduHub.Api.Mapping;

public static class MemberMappings
{
    public static Member ToEntity(this CreateMemberRequest r) =>
        new() { FullName = r.FullName.Trim(), Email = r.Email.Trim().ToLowerInvariant() };

    public static MemberDto ToDto(this Member m) => new(m.Id, m.FullName, m.Email);
}
