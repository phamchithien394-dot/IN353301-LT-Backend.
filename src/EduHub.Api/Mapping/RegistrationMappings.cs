using EduHub.Api.Domain;
using EduHub.Api.Dtos;

namespace EduHub.Api.Mapping;

public static class RegistrationMappings
{
    /// <summary>Requires Registration.Member to be loaded (Include or a loaded tracked entity).</summary>
    public static RegistrationDto ToDto(this Registration r) =>
        new(r.Id, r.MemberId, r.Member.FullName, r.CourseId, r.Status, r.RegisteredAt);
}
