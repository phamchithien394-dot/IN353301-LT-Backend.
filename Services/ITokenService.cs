using EduHub.Api.Data;

namespace EduHub.Api.Services;

public interface ITokenService
{
    /// <summary>Signs a short-lived JWT that carries the user's id, email, roles and claims.</summary>
    Task<TokenResult> CreateAccessTokenAsync(ApplicationUser user);
}

/// <summary>A signed token and its expiry (UTC).</summary>
public record TokenResult(string Token, DateTime ExpiresAt);
