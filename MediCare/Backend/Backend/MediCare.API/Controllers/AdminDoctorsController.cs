using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Admin;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/admin/doctors")]
[Authorize(Policy = "AdminOnly")]
public sealed class AdminDoctorsController : ControllerBase
{
    private readonly IAdminDoctorService _adminDoctorService;

    public AdminDoctorsController(IAdminDoctorService adminDoctorService)
    {
        _adminDoctorService = adminDoctorService;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(PagedResult<AdminDoctorDto>),
        StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDoctors(
        [FromQuery] DoctorApprovalStatus? status,
        [FromQuery] string? keyword,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _adminDoctorService.GetDoctorsAsync(
            status,
            keyword,
            page,
            pageSize,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return Ok(result.Data);
    }

    [HttpGet("{doctorProfileId:guid}")]
    [ProducesResponseType(typeof(AdminDoctorDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDoctor(
        Guid doctorProfileId,
        CancellationToken cancellationToken)
    {
        var result = await _adminDoctorService.GetDoctorAsync(
            doctorProfileId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return Ok(result.Data);
    }

    [HttpPost("{doctorProfileId:guid}/approve")]
    [ProducesResponseType(
        typeof(DoctorStatusChangeResultDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(
        Guid doctorProfileId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _adminDoctorService.ApproveAsync(
            adminUserId,
            doctorProfileId,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return Ok(result.Data);
    }

    [HttpPost("{doctorProfileId:guid}/reject")]
    [ProducesResponseType(
        typeof(DoctorStatusChangeResultDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reject(
        Guid doctorProfileId,
        [FromBody] DoctorDecisionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _adminDoctorService.RejectAsync(
            adminUserId,
            doctorProfileId,
            request.Reason,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return Ok(result.Data);
    }

    [HttpPost("{doctorProfileId:guid}/suspend")]
    [ProducesResponseType(
        typeof(DoctorStatusChangeResultDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Suspend(
        Guid doctorProfileId,
        [FromBody] DoctorDecisionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _adminDoctorService.SuspendAsync(
            adminUserId,
            doctorProfileId,
            request.Reason,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return Ok(result.Data);
    }

    private bool TryGetUserId(out Guid userId)
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue("sub");

        return Guid.TryParse(value, out userId);
    }

    private string? GetClientIpAddress()
    {
        return HttpContext.Connection.RemoteIpAddress?.ToString();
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