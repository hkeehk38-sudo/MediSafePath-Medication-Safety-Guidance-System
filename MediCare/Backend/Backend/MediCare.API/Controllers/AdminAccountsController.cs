using MediCare.Services.AdminAccounts;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/admins")]
public sealed class AdminAccountsController : AdminControllerBase
{
    private readonly IAdminAccountService _service;

    public AdminAccountsController(IAdminAccountService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAdmins(CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var currentUserId)) return Unauthorized();

        var result = await _service.GetAdminsAsync(currentUserId, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateAdminRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var creatorUserId)) return Unauthorized();

        var result = await _service.CreateAdminAsync(
            creatorUserId, request, ClientIp, cancellationToken);

        return result.Succeeded
            ? StatusCode(StatusCodes.Status201Created, result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost("{userId:guid}/deactivate")]
    public Task<IActionResult> Deactivate(Guid userId, CancellationToken cancellationToken)
    {
        return ChangeActive(userId, false, cancellationToken);
    }

    [HttpPost("{userId:guid}/activate")]
    public Task<IActionResult> Activate(Guid userId, CancellationToken cancellationToken)
    {
        return ChangeActive(userId, true, cancellationToken);
    }

    private async Task<IActionResult> ChangeActive(
        Guid userId,
        bool isActive,
        CancellationToken cancellationToken)
    {
        if (!TryGetAdminId(out var actorUserId)) return Unauthorized();

        var result = await _service.SetActiveAsync(
            actorUserId, userId, isActive, ClientIp, cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }
}