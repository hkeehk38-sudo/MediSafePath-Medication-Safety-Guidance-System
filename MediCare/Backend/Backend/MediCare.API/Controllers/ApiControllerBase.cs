using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

public abstract class ApiControllerBase : ControllerBase
{
    protected bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

        return Guid.TryParse(value, out userId);
    }

    protected string? GetClientIpAddress()
    {
        return HttpContext.Connection.RemoteIpAddress?.ToString();
    }

    protected IActionResult MapFailure(ServiceError error, string? message)
    {
        var body = new { message };

        return error switch
        {
            ServiceError.ValidationFailed => BadRequest(body),
            ServiceError.NotFound => NotFound(body),
            ServiceError.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            ServiceError.Unauthorized => Unauthorized(body),
            ServiceError.Conflict => Conflict(body),
            _ => StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = "An unexpected error occurred." })
        };
    }

    protected IActionResult MapFailure<T>(ServiceResult<T> result)
    {
        return MapFailure(result.Error, result.Message);
    }
}