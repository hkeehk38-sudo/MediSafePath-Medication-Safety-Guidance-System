using MediCare.Data.Entities;

namespace MediCare.Data.Repositories.Interfaces;

public interface IAuditLogRepository
{
    Task AddAsync(
        AuditLog auditLog,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> GetLogsAsync(
        Guid? patientProfileId,
        Guid? actorUserId,
        string? entityType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}