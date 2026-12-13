using MediCare.Services.Reporting;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/reports")]
public sealed class AdminReportsController : AdminControllerBase
{
    private readonly IReportService _service;

    public AdminReportsController(IReportService service)
    {
        _service = service;
    }

    [HttpGet("overview")]
    public async Task<IActionResult> Overview(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetOverviewAsync(from, to, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("appointments/monthly")]
    public async Task<IActionResult> MonthlyAppointments(
        [FromQuery] int? year,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetMonthlyAppointmentsAsync(year, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("revenue/monthly")]
    public async Task<IActionResult> MonthlyRevenue(
        [FromQuery] int? year,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetMonthlyRevenueAsync(year, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("doctors/top")]
    public async Task<IActionResult> TopDoctors(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int take = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.GetTopDoctorsAsync(from, to, take, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("specializations/top")]
    public async Task<IActionResult> TopSpecializations(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        [FromQuery] int take = 10,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.GetTopSpecializationsAsync(from, to, take, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("patients/trends")]
    public async Task<IActionResult> PatientTrends(CancellationToken cancellationToken)
    {
        var result = await _service.GetPatientTrendsAsync(cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }
}