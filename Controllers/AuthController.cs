using System.Security.Claims;
using EduHub.Api.Data;
using EduHub.Api.Dtos;
using EduHub.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(UserManager<ApplicationUser> users, ITokenService tokens) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await users.FindByEmailAsync(email) is not null)
            return Problem(title: "Conflict", detail: "This email is already registered.",
                statusCode: StatusCodes.Status409Conflict);

        var user = new ApplicationUser
        {
            UserName = email, Email = email,
            FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(),
        };
        var created = await users.CreateAsync(user, request.Password);
        if (!created.Succeeded)
        {
            foreach (var error in created.Errors)
                ModelState.AddModelError("Password", error.Description);
            return ValidationProblem(ModelState);
        }

        await users.AddToRoleAsync(user, IdentitySeeder.MemberRole);
        var roles = (await users.GetRolesAsync(user)).ToList();
        var dto = new UserDto(user.Id, email, user.FirstName, user.LastName, roles);
        return Created("/api/auth/me", dto);
    }

    [HttpPost("login")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim().ToLowerInvariant());
        if (user is null || !await users.CheckPasswordAsync(user, request.Password))
            return Problem(title: "Unauthorized", detail: "Invalid email or password.",
                statusCode: StatusCodes.Status401Unauthorized);

        var token = await tokens.CreateAccessTokenAsync(user);
        return Ok(new TokenResponse(token.Token, token.ExpiresAt));
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<MeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Me()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var email = User.FindFirstValue(ClaimTypes.Email);
        var roles = User.FindAll(ClaimTypes.Role).Select(c => c.Value).ToList();
        return Ok(new MeDto(userId, email, roles, User.IsInRole(IdentitySeeder.AdminRole)));
    }
}
