using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.Notifications;
using MediCare.Services.Interfaces;

namespace MediCare.Services.Services;

public sealed class NotificationService : INotificationService
{
    private readonly INotificationRepository _notifications;

    public NotificationService(INotificationRepository notifications)
    {
        _notifications = notifications;
    }

    public async Task<ServiceResult<PagedResult<NotificationDto>>> GetMyAsync(
        Guid userId,
        bool unreadOnly,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 50);

        var (items, totalCount) = await _notifications.GetForUserAsync(
            userId,
            unreadOnly,
            page,
            pageSize,
            cancellationToken);

        var dtos = items.Select(MapToDto).ToList();

        return ServiceResult<PagedResult<NotificationDto>>.Success(
            new PagedResult<NotificationDto>(
                dtos,
                page,
                pageSize,
                totalCount));
    }

    public async Task<ServiceResult<int>> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var count = await _notifications.CountUnreadAsync(
            userId,
            cancellationToken);

        return ServiceResult<int>.Success(count);
    }

    public async Task<ServiceResult<bool>> MarkAsReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        var found = await _notifications.MarkAsReadAsync(
            userId,
            notificationId,
            DateTime.UtcNow,
            cancellationToken);

        if (!found)
        {
            return ServiceResult<bool>.Failure(
                ServiceError.NotFound,
                "Notification was not found.");
        }

        return ServiceResult<bool>.Success(true);
    }

    public async Task<ServiceResult<int>> MarkAllAsReadAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var updated = await _notifications.MarkAllAsReadAsync(
            userId,
            DateTime.UtcNow,
            cancellationToken);

        return ServiceResult<int>.Success(updated);
    }

    private static NotificationDto MapToDto(Notification notification)
    {
        var (title, message) = Describe(notification.Type);

        return new NotificationDto(
            notification.Id,
            notification.Type,
            title,
            message,
            notification.AppointmentId,
            notification.ReadAtUtc is not null,
            notification.CreatedAtUtc,
            notification.ReadAtUtc);
    }

    private static (string Title, string Message) Describe(string type)
    {
        return type switch
        {
            "NewAppointmentRequest" => (
                "New appointment request",
                "A patient requested a new appointment."),
            "AppointmentConfirmed" => (
                "Appointment confirmed",
                "Your appointment was confirmed by the doctor."),
            "AppointmentRejected" => (
                "Appointment rejected",
                "Your appointment request was rejected."),
            "AppointmentCancelled" => (
                "Appointment cancelled",
                "An appointment was cancelled."),
            "AppointmentRescheduled" => (
                "Appointment rescheduled",
                "An appointment was moved to a new time."),
            "AppointmentCompleted" => (
                "Visit completed",
                "Your visit was marked as completed."),
            "AppointmentNoShow" => (
                "Marked as no-show",
                "Your appointment was marked as a no-show."),
            "DoctorApproved" => (
                "Account approved",
                "Your doctor account was approved. You can now manage your schedule."),
            "DoctorRejected" => (
                "Account rejected",
                "Your doctor registration was rejected. Contact the clinic for details."),
            "DoctorSuspended" => (
                "Account suspended",
                "Your doctor account was suspended. Contact the clinic for details."),
            _ => ("Notification", "You have a new notification.")
        };
    }
}