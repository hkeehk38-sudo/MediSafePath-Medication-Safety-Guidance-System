using System.Security.Claims;
using MediCare.Data.Enums;
using MediCare.Services.DTOs;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[ApiController]
[Route("api/doctors/me")]
[Authorize(Policy = "ApprovedDoctor")]
public sealed class DoctorScheduleController : ApiControllerBase
{
    private readonly IDoctorScheduleService _scheduleService;

    public DoctorScheduleController(IDoctorScheduleService scheduleService)
    {
        _scheduleService = scheduleService;
    }

    [HttpPut("schedule")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> SaveSchedule(
        [FromBody] SaveDoctorScheduleRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var doctorUserId))
        {
            return Unauthorized();
        }

        var result = await _scheduleService.SaveScheduleAsync(
            doctorUserId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return NoContent();
    }

    [HttpPost("time-off")]
    [ProducesResponseType(
        typeof(CreateDoctorTimeOffResultDto),
        StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> AddTimeOff(
        [FromBody] CreateDoctorTimeOffRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var doctorUserId))
        {
            return Unauthorized();
        }

        var result = await _scheduleService.AddTimeOffAsync(
            doctorUserId,
            request,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return StatusCode(
            StatusCodes.Status201Created,
            result.Data);
    }

    [HttpDelete("time-off/{timeOffId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveTimeOff(
        Guid timeOffId,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var doctorUserId))
        {
            return Unauthorized();
        }

        var result = await _scheduleService.RemoveTimeOffAsync(
            doctorUserId,
            timeOffId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return NoContent();
    }

    [HttpGet("schedule")]
    [ProducesResponseType(typeof(DoctorScheduleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSchedule(
    CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var doctorUserId))
        {
            return Unauthorized();
        }

        var result = await _scheduleService.GetScheduleAsync(
            doctorUserId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return Ok(result.Data);
    }

    [HttpGet("time-off")]
    [ProducesResponseType(
        typeof(IReadOnlyList<DoctorTimeOffDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetTimeOff(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var doctorUserId))
        {
            return Unauthorized();
        }

        var result = await _scheduleService.GetTimeOffAsync(
            doctorUserId,
            cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return Ok(result.Data);
    }
}