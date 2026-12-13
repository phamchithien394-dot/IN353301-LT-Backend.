using System.ComponentModel.DataAnnotations;
using EduHub.Api.Dtos;
using EduHub.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CoursesController : ControllerBase
{
    private readonly ICourseService _courses;
    public CoursesController(ICourseService courses) => _courses = courses;

    /// <summary>List courses (search by title, paged) with the number of active registrations.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<CourseDetailDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<CourseDetailDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery, Range(1, 10_000)] int page = 1,
        [FromQuery, Range(1, 100)] int size = 10)
        => Ok(await _courses.GetAllAsync(search, page, size));

    [HttpGet("{id:int}")]
    [ProducesResponseType<CourseDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CourseDetailDto>> GetById(int id)
    {
        var dto = await _courses.GetAsync(id);
        return dto is null
            ? Problem(title: "Not Found", detail: $"Course {id} does not exist.", statusCode: StatusCodes.Status404NotFound)
            : Ok(dto);
    }

    [HttpPost]
    [ProducesResponseType<CourseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(CreateCourseRequest request)
    {
        var result = await _courses.CreateAsync(request);   // 400 is automatic when the DTO is invalid
        return this.ToActionResult(result,
            dto => CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto));
    }

    [HttpPut("{id:int}")]
    [ProducesResponseType<CourseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, UpdateCourseRequest request)
        => this.ToActionResult(await _courses.UpdateAsync(id, request), dto => Ok(dto));

    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id)
        => this.ToActionResult(await _courses.DeleteAsync(id), _ => NoContent());
}
