using MediCare.Services.DoctorManagement;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/doctors/{doctorProfileId:guid}/profile")]
public sealed class AdminDoctorProfilesController : AdminControllerBase
{
    private readonly IDoctorProfileService _service;

    public AdminDoctorProfilesController(IDoctorProfileService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get(
        Guid doctorProfileId,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetForAdminAsync(doctorProfileId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        Guid doctorProfileId,
        [FromBody] AdminUpdateDoctorProfileRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId)) return Unauthorized();

        var result = await _service.UpdateForAdminAsync(
            adminUserId, doctorProfileId, request, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }
}