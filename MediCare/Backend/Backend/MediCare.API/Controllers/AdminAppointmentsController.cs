using MediCare.Services.AdminManagement;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/appointments")]
public sealed class AdminAppointmentsController : AdminControllerBase
{
    private readonly IAdminAppointmentService _service;

    public AdminAppointmentsController(IAdminAppointmentService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAppointments(
        [FromQuery] AdminAppointmentFilter filter,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetAppointmentsAsync(filter, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }
}