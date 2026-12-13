using MediCare.Services.AdminManagement;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/patients")]
public sealed class AdminPatientsController : AdminControllerBase
{
    private readonly IAdminPatientService _service;

    public AdminPatientsController(IAdminPatientService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetPatients(
        [FromQuery] bool? isActive,
        [FromQuery] string? keyword,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.GetPatientsAsync(
            isActive, keyword, page, pageSize, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("{patientProfileId:guid}")]
    public async Task<IActionResult> GetPatient(
        Guid patientProfileId,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetPatientAsync(patientProfileId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost("{patientProfileId:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(
        Guid patientProfileId,
        [FromBody] PatientDeactivateRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _service.DeactivateAsync(
            adminUserId, patientProfileId, request.Reason, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost("{patientProfileId:guid}/activate")]
    public async Task<IActionResult> Activate(
        Guid patientProfileId,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _service.ActivateAsync(
            adminUserId, patientProfileId, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }
}