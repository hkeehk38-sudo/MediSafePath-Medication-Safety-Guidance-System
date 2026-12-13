using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/prescriptions")]
[Authorize]
public sealed class PrescriptionsController : ApiControllerBase
{
    private readonly IPrescriptionService _prescriptionService;

    public PrescriptionsController(IPrescriptionService prescriptionService)
    {
        _prescriptionService = prescriptionService;
    }

    [HttpPost]
    [Authorize(Policy = "ApprovedDoctor")]
    [ProducesResponseType(typeof(PrescriptionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create(
        CreatePrescriptionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _prescriptionService.CreateAsync(
            userId,
            request,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { prescriptionId = result.Data!.Id },
            result.Data);
    }

    [HttpPost("{prescriptionId:guid}/supersede")]
    [Authorize(Policy = "ApprovedDoctor")]
    [ProducesResponseType(typeof(PrescriptionDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Supersede(
        Guid prescriptionId,
        SupersedePrescriptionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _prescriptionService.SupersedeAsync(
            userId,
            prescriptionId,
            request,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return CreatedAtAction(
            nameof(GetById),
            new { prescriptionId = result.Data!.Id },
            result.Data);
    }

    [HttpPost("{prescriptionId:guid}/cancel")]
    [Authorize(Policy = "ApprovedDoctor")]
    [ProducesResponseType(typeof(PrescriptionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(
        Guid prescriptionId,
        CancelPrescriptionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _prescriptionService.CancelAsync(
            userId,
            prescriptionId,
            request,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpGet("{prescriptionId:guid}")]
    [ProducesResponseType(typeof(PrescriptionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid prescriptionId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        var result = await _prescriptionService.GetByIdAsync(
            userId,
            role,
            prescriptionId,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpGet("my")]
    [Authorize(Policy = "PatientOnly")]
    [ProducesResponseType(typeof(PagedResultDto<PrescriptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetMyPrescriptions(
        [FromQuery] PrescriptionStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _prescriptionService.GetMyPrescriptionsAsync(
            userId,
            status,
            page,
            pageSize,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpGet("doctor")]
    [Authorize(Policy = "ApprovedDoctor")]
    [ProducesResponseType(typeof(PagedResultDto<PrescriptionDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetDoctorPrescriptions(
        [FromQuery] Guid? patientProfileId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _prescriptionService.GetDoctorPrescriptionsAsync(
            userId,
            patientProfileId,
            page,
            pageSize,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }
}