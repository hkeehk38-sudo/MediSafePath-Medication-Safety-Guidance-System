using MediCare.Services.AdminManagement;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/specializations")]
public sealed class AdminSpecializationsController : AdminControllerBase
{
    private readonly IAdminSpecializationService _service;

    public AdminSpecializationsController(IAdminSpecializationService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] bool includeInactive = true,
        CancellationToken cancellationToken = default)
    {
        var result = await _service.GetAllAsync(includeInactive, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpGet("{specializationId:guid}")]
    public async Task<IActionResult> GetOne(
        Guid specializationId,
        CancellationToken cancellationToken)
    {
        var result = await _service.GetAsync(specializationId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] SaveSpecializationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _service.CreateAsync(
            adminUserId, request, ClientIp, cancellationToken);

        if (!result.Succeeded)
        {
            return MapFailure(result.Error, result.Message);
        }

        return CreatedAtAction(
            nameof(GetOne),
            new { specializationId = result.Data!.Id },
            result.Data);
    }

    [HttpPut("{specializationId:guid}")]
    public async Task<IActionResult> Update(
        Guid specializationId,
        [FromBody] SaveSpecializationRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _service.UpdateAsync(
            adminUserId, specializationId, request, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost("{specializationId:guid}/deactivate")]
    public Task<IActionResult> Deactivate(
        Guid specializationId,
        CancellationToken cancellationToken)
    {
        return ChangeActive(specializationId, false, cancellationToken);
    }

    [HttpPost("{specializationId:guid}/activate")]
    public Task<IActionResult> Activate(
        Guid specializationId,
        CancellationToken cancellationToken)
    {
        return ChangeActive(specializationId, true, cancellationToken);
    }

    [HttpDelete("{specializationId:guid}")]
    public async Task<IActionResult> Delete(
        Guid specializationId,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _service.DeleteAsync(
            adminUserId, specializationId, ClientIp, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : MapFailure(result.Error, result.Message);
    }

    private async Task<IActionResult> ChangeActive(
        Guid specializationId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var adminUserId))
        {
            return Unauthorized();
        }

        var result = await _service.SetActiveAsync(
            adminUserId, specializationId, isActive, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }
}