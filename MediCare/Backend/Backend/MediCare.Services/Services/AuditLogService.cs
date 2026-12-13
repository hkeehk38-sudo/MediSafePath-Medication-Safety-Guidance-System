using MediCare.Data.Entities;
using MediCare.Data.Repositories.Interfaces;
using MediCare.Services.DTOs;
using MediCare.Services.DTOs.MedicalRecords;
using MediCare.Services.Interfaces;

namespace MediCare.Services.Services;

public sealed class AuditLogService : IAuditLogService
{
    private readonly IUnitOfWork _unitOfWork;

    public AuditLogService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task LogAsync(
        Guid actorUserId,
        string action,
        string entityType,
        string entityId,
        Guid? patientProfileId,
        string? ipAddress,
        string? details = null,
        CancellationToken cancellationToken = default)
    {
        var auditLog = new AuditLog
        {
            ActorUserId = actorUserId,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            PatientProfileId = patientProfileId,
            OccurredAtUtc = DateTime.UtcNow,
            IpAddress = ipAddress,
            Details = details
        };

        await _unitOfWork.AuditLogs.AddAsync(auditLog, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ServiceResult<PagedResultDto<AuditLogDto>>> GetLogsAsync(
        Guid? patientProfileId,
        Guid? actorUserId,
        string? entityType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var (items, totalCount) = await _unitOfWork.AuditLogs.GetLogsAsync(
            patientProfileId,
            actorUserId,
            entityType,
            normalizedPage,
            normalizedPageSize,
            cancellationToken);

        var dtos = items
            .Select(log => new AuditLogDto(
                log.Id,
                log.ActorUserId,
                log.ActorUser?.FullName ?? "Unknown",
                log.Action,
                log.EntityType,
                log.EntityId,
                log.PatientProfileId,
                log.OccurredAtUtc,
                log.IpAddress,
                log.Details))
            .ToList();

        return ServiceResult<PagedResultDto<AuditLogDto>>.Success(
            new PagedResultDto<AuditLogDto>(
                dtos,
                totalCount,
                normalizedPage,
                normalizedPageSize));
    }
}