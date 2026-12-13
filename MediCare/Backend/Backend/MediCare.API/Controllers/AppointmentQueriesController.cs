using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.AppointmentQueries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/appointments")]
public sealed class AppointmentQueriesController : ControllerBase
{
    private readonly IAppointmentQueryService _service;

    public AppointmentQueriesController(IAppointmentQueryService service)
    {
        _service = service;
    }

    
    [HttpGet("my/search")]
    [Authorize(Policy = "PatientOnly")]
    public async Task<IActionResult> SearchMine(
        [FromQuery] AppointmentListFilter filter,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.SearchForPatientAsync(userId, filter, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("doctor/search")]
    [Authorize(Policy = "ApprovedDoctor")]
    public async Task<IActionResult> SearchDoctor(
        [FromQuery] AppointmentListFilter filter,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.SearchForDoctorAsync(userId, filter, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    
    [HttpGet("doctor/calendar")]
    [Authorize(Policy = "ApprovedDoctor")]
    public async Task<IActionResult> DoctorCalendar(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] AppointmentStatus? status,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        if (from is null || to is null)
        {
            return BadRequest(new { message = "'from' and 'to' are required (yyyy-MM-dd)." });
        }

        var result = await _service.GetDoctorCalendarAsync(
            userId, from.Value, to.Value, status, cancellationToken);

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