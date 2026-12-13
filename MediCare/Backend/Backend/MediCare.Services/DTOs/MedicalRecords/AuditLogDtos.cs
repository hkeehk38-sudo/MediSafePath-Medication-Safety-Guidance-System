namespace MediCare.Services.DTOs.MedicalRecords;

public sealed record AuditLogDto(
    long Id,
    Guid ActorUserId,
    string ActorName,
    string Action,
    string EntityType,
    string EntityId,
    Guid? PatientProfileId,
    DateTime OccurredAtUtc,
    string? IpAddress,
    string? Details);