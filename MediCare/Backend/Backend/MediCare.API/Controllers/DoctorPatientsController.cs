using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/doctors/me/patients")]
[Authorize(Policy = "ApprovedDoctor")]
public sealed class DoctorPatientsController : ControllerBase
{
    private readonly IPatientSummaryService _service;

    public DoctorPatientsController(IPatientSummaryService service)
    {
        _service = service;
    }

    [HttpGet("{patientProfileId:guid}/summary")]
    [ProducesResponseType(typeof(DoctorPatientSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetSummary(
        Guid patientProfileId,
        CancellationToken cancellationToken)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(value, out var doctorUserId))
        {
            return Unauthorized();
        }

        var result = await _service.GetForDoctorAsync(
            doctorUserId,
            patientProfileId,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            cancellationToken);

        if (result.Succeeded)
        {
            return Ok(result.Data);
        }

        var body = new { message = result.Message };

        return result.Error switch
        {
            ServiceError.NotFound => NotFound(body),
            ServiceError.Forbidden => StatusCode(StatusCodes.Status403Forbidden, body),
            ServiceError.Unauthorized => Unauthorized(body),
            _ => StatusCode(
                StatusCodes.Status500InternalServerError,
                new { message = "An unexpected error occurred." })
        };
    }
}