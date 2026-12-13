using MediCare.Services.AdminManagement;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/settings")]
public sealed class AdminSettingsController : AdminControllerBase
{
    private readonly IAdminSettingsService _service;

    public AdminSettingsController(IAdminSettingsService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await _service.GetAsync(cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        [FromBody] UpdateClinicSettingsRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _service.UpdateAsync(
            adminUserId, request, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }
}