using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.NotificationPreferences;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/notifications/preferences")]
[Authorize]
public sealed class NotificationPreferencesController : ControllerBase
{
    private readonly INotificationPreferenceService _service;

    public NotificationPreferencesController(INotificationPreferenceService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(typeof(NotificationPreferencesDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.GetAsync(userId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPut]
    [ProducesResponseType(typeof(NotificationPreferencesDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(
        [FromBody] UpdateNotificationPreferencesRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.UpdateAsync(userId, request, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

        return Guid.TryParse(value, out userId);
    }

    private IActionResult MapFailure(ServiceError error, string? message)
    {
        var body = new { message };

        return error switch
        {
            ServiceError.NotFound => NotFound(body),
            ServiceError.ValidationFailed => BadRequest(body),
            ServiceError.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            ServiceError.Unauthorized => Unauthorized(body),
            ServiceError.Conflict => Conflict(body),
            _ => StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = "An unexpected error occurred." })
        };
    }
}