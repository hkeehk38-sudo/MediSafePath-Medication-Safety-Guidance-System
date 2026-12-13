using MediCare.Data.Enums;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using MediCare.Services.DTOs;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/patients/me")]
[Authorize(Policy = "PatientOnly")]
public sealed class PatientProfileController : ControllerBase
{
    private readonly IPatientProfileService _service;

    public PatientProfileController(IPatientProfileService service)
    {
        _service = service;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PatientProfileDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.GetMyProfileAsync(userId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPut]
    [ProducesResponseType(typeof(PatientProfileDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdatePatientProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.UpdateMyProfileAsync(
            userId, request, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("allergies")]
    [ProducesResponseType(typeof(IReadOnlyList<PatientAllergyDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAllergies(
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.GetMyAllergiesAsync(
            userId, includeInactive, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost("allergies")]
    [ProducesResponseType(typeof(PatientAllergyDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddAllergy(
        [FromBody] SaveAllergyRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.AddAllergyAsync(
            userId, request, ClientIp, cancellationToken);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPut("allergies/{allergyId:guid}")]
    [ProducesResponseType(typeof(PatientAllergyDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateAllergy(
        Guid allergyId,
        [FromBody] UpdateAllergyRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.UpdateAllergyAsync(
            userId, allergyId, request, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpDelete("allergies/{allergyId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveAllergy(
        Guid allergyId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized();

        var result = await _service.RemoveAllergyAsync(
            userId, allergyId, ClientIp, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : MapFailure(result.Error, result.Message);
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

        return Guid.TryParse(value, out userId);
    }

    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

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