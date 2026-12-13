using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Notifications;

namespace MediCare.Services.Interfaces;

public interface INotificationService
{
    Task<ServiceResult<PagedResult<NotificationDto>>> GetMyAsync(
        Guid userId,
        bool unreadOnly,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<bool>> MarkAsReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<int>> MarkAllAsReadAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}