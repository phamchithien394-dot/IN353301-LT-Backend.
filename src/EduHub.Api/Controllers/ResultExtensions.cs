using EduHub.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EduHub.Api.Controllers;

public static class ResultExtensions
{
    /// <summary>Maps a ServiceResult to 404 or 409 Problem Details, or runs <paramref name="onSuccess"/>.</summary>
    public static IActionResult ToActionResult<T>(
        this ControllerBase controller, ServiceResult<T> result, Func<T, IActionResult> onSuccess)
        => result.Error switch
        {
            ErrorKind.None => onSuccess(result.Value!),
            ErrorKind.NotFound => controller.Problem(
                title: "Not Found", detail: result.Message, statusCode: StatusCodes.Status404NotFound),
            ErrorKind.Conflict => controller.Problem(
                title: "Conflict", detail: result.Message, statusCode: StatusCodes.Status409Conflict),
            _ => controller.Problem(statusCode: StatusCodes.Status500InternalServerError),
        };
}
