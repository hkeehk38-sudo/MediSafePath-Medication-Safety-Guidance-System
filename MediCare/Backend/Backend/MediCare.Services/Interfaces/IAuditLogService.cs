using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;

namespace MediCare.Services.Interfaces;

public interface IAuditLogService
{
    Task LogAsync(
        Guid actorUserId,
        string action,
        string entityType,
        string entityId,
        Guid? patientProfileId,
        string? ipAddress,
        string? details = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<PagedResultDto<AuditLogDto>>> GetLogsAsync(
        Guid? patientProfileId,
        Guid? actorUserId,
        string? entityType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}