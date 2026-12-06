using EduHub.Api.Domain;
using EduHub.Api.Dtos;
using EduHub.Api.Security;
using Microsoft.AspNetCore.Authorization;
using EduHub.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Api.Controllers;

[ApiController]
[Authorize]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[Route("api")]
public class RegistrationsController : ControllerBase
{
    private readonly IRegistrationService _registrations;
    public RegistrationsController(IRegistrationService registrations) => _registrations = registrations;

    /// <summary>Registrations of one course, optionally filtered by status.</summary>
    [HttpGet("courses/{courseId:int}/registrations")]
    [Authorize(Policy = AuthPolicies.AdminOnly)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<IReadOnlyList<RegistrationDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByCourse(int courseId, [FromQuery] RegistrationStatus? status)
        => this.ToActionResult(await _registrations.GetByCourseAsync(courseId, status), list => Ok(list));

    [HttpPost("courses/{courseId:int}/registrations")]
    [ProducesResponseType<RegistrationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(int courseId, CreateRegistrationRequest request)
    {
        var result = await _registrations.RegisterAsync(courseId, request.MemberId);
        return this.ToActionResult(result, dto => Created($"/api/registrations/{dto.Id}", dto));
    }

    /// <summary>Confirm or cancel a registration.</summary>
    [HttpPatch("registrations/{id:int}")]
    [ProducesResponseType<RegistrationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeStatus(int id, UpdateRegistrationStatusRequest request)
        => this.ToActionResult(await _registrations.ChangeStatusAsync(id, request.Status!.Value), dto => Ok(dto));
}
