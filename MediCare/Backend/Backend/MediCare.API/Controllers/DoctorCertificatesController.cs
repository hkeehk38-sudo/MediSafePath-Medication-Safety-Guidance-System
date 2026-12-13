using System.Security.Claims;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Services.DTOs.Doctors;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/doctor-certificates")]
[Authorize]
public sealed class DoctorCertificatesController : ApiControllerBase
{
    private readonly IDoctorCertificateService _certificateService;

    public DoctorCertificatesController(IDoctorCertificateService certificateService)
    {
        _certificateService = certificateService;
    }

    [HttpPost]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [Authorize(Policy = "DoctorOnly")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(DoctorCertificateDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Upload(
        [FromForm] UploadDoctorCertificateForm form,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        if (form.File is null || form.File.Length == 0)
        {
            return BadRequest(new { message = "Certificate file is required." });
        }

        await using var stream = form.File.OpenReadStream();

        var result = await _certificateService.UploadAsync(
            userId,
            form.CertificateType,
            stream,
            form.File.FileName,
            form.File.ContentType,
            form.File.Length,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return CreatedAtAction(
            nameof(Download),
            new { certificateId = result.Data!.Id },
            result.Data);
    }

    [HttpGet("my")]
    [Authorize(Policy = "DoctorOnly")]
    [ProducesResponseType(typeof(IReadOnlyList<DoctorCertificateDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetMyCertificates(CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _certificateService.GetMyCertificatesAsync(
            userId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpGet("{certificateId:guid}/download")]
    [Authorize(Roles = $"{MediCareRoles.Doctor},{MediCareRoles.Admin}")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(
        Guid certificateId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        var result = await _certificateService.DownloadAsync(
            userId,
            role,
            certificateId,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        var (stream, contentType, fileName) = result.Data!;
        return File(stream, contentType, fileName);
    }

    [HttpDelete("{certificateId:guid}")]
    [Authorize(Policy = "DoctorOnly")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid certificateId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var result = await _certificateService.DeleteAsync(
            userId,
            certificateId,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return NoContent();
    }

    public sealed class UploadDoctorCertificateForm
    {
        public DoctorCertificateType CertificateType { get; set; }
        public IFormFile File { get; set; } = null!;
    }
}