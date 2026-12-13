using MediCare.Services.DTOs.Doctors;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/admin/doctors")]
[Authorize(Policy = "AdminOnly")]
public sealed class AdminDoctorCertificatesController : ApiControllerBase
{
    private readonly IDoctorCertificateService _certificateService;

    public AdminDoctorCertificatesController(IDoctorCertificateService certificateService)
    {
        _certificateService = certificateService;
    }

    [HttpGet("{doctorProfileId:guid}/certificates")]
    [ProducesResponseType(typeof(IReadOnlyList<DoctorCertificateDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDoctorCertificates(
        Guid doctorProfileId,
        CancellationToken cancellationToken)
    {
        var result = await _certificateService.GetDoctorCertificatesAsync(
            doctorProfileId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpPost("certificates/{certificateId:guid}/approve")]
    [ProducesResponseType(typeof(DoctorCertificateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ApproveCertificate(
        Guid certificateId,
        [FromBody] ReviewCertificateRequest? request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _certificateService.ReviewAsync(
            adminUserId,
            certificateId,
            isApproved: true,
            request?.Notes,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpPost("certificates/{certificateId:guid}/reject")]
    [ProducesResponseType(typeof(DoctorCertificateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RejectCertificate(
        Guid certificateId,
        [FromBody] ReviewCertificateRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _certificateService.ReviewAsync(
            adminUserId,
            certificateId,
            isApproved: false,
            request.Notes,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }
}