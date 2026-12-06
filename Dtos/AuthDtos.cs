using System.ComponentModel.DataAnnotations;

namespace EduHub.Api.Dtos;

/// <summary>Request DTO for POST /api/auth/register.</summary>
public class RegisterRequest
{
    [Required, EmailAddress, StringLength(256)]
    public string Email { get; set; } = "";

    [Required, StringLength(100, MinimumLength = 8)]
    public string Password { get; set; } = "";

    [Required, StringLength(100)]
    public string FirstName { get; set; } = "";

    [Required, StringLength(100)]
    public string LastName { get; set; } = "";
}

/// <summary>Request DTO for POST /api/auth/login.</summary>
public class LoginRequest
{
    [Required, EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";
}

/// <summary>Response of a successful login: the signed access token and when it stops being valid (UTC).</summary>
public record TokenResponse(string Token, DateTime ExpiresAt);

/// <summary>Response of a successful registration.</summary>
public record UserDto(string Id, string Email, string FirstName, string LastName, IReadOnlyList<string> Roles);

/// <summary>Response of GET /api/auth/me: what the server learned about the caller from the token.</summary>
public record MeDto(string? UserId, string? Email, IReadOnlyList<string> Roles, bool IsAdmin);
