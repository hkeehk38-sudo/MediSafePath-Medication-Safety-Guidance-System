using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/medical-documents")]
[Authorize]
public sealed class MedicalDocumentsController : ApiControllerBase
{
    private readonly IMedicalDocumentService _documentService;

    public MedicalDocumentsController(IMedicalDocumentService documentService)
    {
        _documentService = documentService;
    }

    [HttpPost]
    [RequestSizeLimit(12 * 1024 * 1024)]
    [Authorize(Policy = "PatientOrApprovedDoctor")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(MedicalDocumentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Upload(
        [FromForm] UploadMedicalDocumentForm form,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        if (form.File is null || form.File.Length == 0)
        {
            return BadRequest(new { message = "File is required." });
        }

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        await using var stream = form.File.OpenReadStream();

        var result = await _documentService.UploadAsync(
            userId,
            role,
            form.PatientProfileId,
            form.MedicalRecordId,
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
            new { documentId = result.Data!.Id },
            result.Data);
    }

    [HttpGet("patients/{patientProfileId:guid}")]
    [Authorize(Policy = "PatientOrApprovedDoctor")]
    [ProducesResponseType(typeof(IReadOnlyList<MedicalDocumentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetPatientDocuments(
        Guid patientProfileId,
        [FromQuery] Guid? medicalRecordId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        var result = await _documentService.GetPatientDocumentsAsync(
            userId,
            role,
            patientProfileId,
            medicalRecordId,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return Ok(result.Data);
    }

    [HttpGet("{documentId:guid}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        var result = await _documentService.DownloadAsync(
            userId,
            role,
            documentId,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        var (stream, contentType, fileName) = result.Data!;
        return File(stream, contentType, fileName);
    }

    [HttpDelete("{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

        var result = await _documentService.DeleteAsync(
            userId,
            role,
            documentId,
            GetClientIpAddress(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result);
        }

        return NoContent();
    }

    public sealed class UploadMedicalDocumentForm
    {
        public Guid PatientProfileId { get; set; }
        public Guid? MedicalRecordId { get; set; }
        public IFormFile File { get; set; } = null!;
    }
}