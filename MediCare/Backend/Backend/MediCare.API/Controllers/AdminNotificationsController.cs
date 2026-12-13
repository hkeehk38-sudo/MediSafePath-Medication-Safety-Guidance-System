using MediCare.Services.NotificationDelivery;
using Microsoft.AspNetCore.Mvc;

namespace MediCare.API.Controllers;

[Route("api/admin/notifications")]
public sealed class AdminNotificationsController : AdminControllerBase
{
    private readonly INotificationEmailService _service;

    public AdminNotificationsController(INotificationEmailService service)
    {
        _service = service;
    }

    [HttpGet("email-status")]
    [ProducesResponseType(typeof(EmailQueueStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetEmailStatus(CancellationToken cancellationToken)
    {
        var result = await _service.GetStatusAsync(cancellationToken);

        return result.Succeeded
            ? Ok(result.Data)
            : MapFailure(result.Error, result.Message);
    }

    [HttpPost("email/{notificationId:guid}/retry")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Retry(
        Guid notificationId,
        CancellationToken cancellationToken)
    {
        var result = await _service.RetryFailedAsync(notificationId, cancellationToken);

        return result.Succeeded
            ? NoContent()
            : MapFailure(result.Error, result.Message);
    }
}