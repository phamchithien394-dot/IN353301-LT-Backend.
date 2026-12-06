using System.ComponentModel.DataAnnotations;
using EduHub.Api.Dtos;
using EduHub.Api.Security;
using Microsoft.AspNetCore.Authorization;
using EduHub.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthPolicies.AdminOnly)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[Route("api/[controller]")]
public class MembersController : ControllerBase
{
    private readonly IMemberService _members;
    public MembersController(IMemberService members) => _members = members;

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<MemberDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MemberDto>>> GetAll(
        [FromQuery, Range(1, 10_000)] int page = 1,
        [FromQuery, Range(1, 100)] int size = 10)
        => Ok(await _members.GetAllAsync(page, size));

    [HttpGet("{id:int}")]
    [ProducesResponseType<MemberDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MemberDto>> GetById(int id)
    {
        var dto = await _members.GetAsync(id);
        return dto is null
            ? Problem(title: "Not Found", detail: $"Member {id} does not exist.", statusCode: StatusCodes.Status404NotFound)
            : Ok(dto);
    }

    [HttpPost]
    [ProducesResponseType<MemberDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateMemberRequest request)
        => this.ToActionResult(await _members.CreateAsync(request),
            dto => CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto));
}
