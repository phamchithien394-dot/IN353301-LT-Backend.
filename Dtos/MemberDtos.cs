using System.ComponentModel.DataAnnotations;

namespace EduHub.Api.Dtos;

public record MemberDto(int Id, string FullName, string Email);

public class CreateMemberRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public string FullName { get; set; } = "";

    [Required, EmailAddress, StringLength(150)]
    public string Email { get; set; } = "";
}
