namespace MediCare.Services.DTOs.Notifications;

public sealed record NotificationDto(
    Guid Id,
    string Type,
    string Title,
    string Message,
    Guid? AppointmentId,
    bool IsRead,
    DateTime CreatedAtUtc,
    DateTime? ReadAtUtc);