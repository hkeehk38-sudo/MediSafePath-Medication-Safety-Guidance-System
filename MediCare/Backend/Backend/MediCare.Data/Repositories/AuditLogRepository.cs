using MediCare.Data.Entities;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class AuditLogRepository : IAuditLogRepository
{
    private readonly MediCareDbContext _dbContext;

    public AuditLogRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(
        AuditLog auditLog,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.AuditLogs.AddAsync(auditLog, cancellationToken);
    }

    public async Task<(IReadOnlyList<AuditLog> Items, int TotalCount)> GetLogsAsync(
        Guid? patientProfileId,
        Guid? actorUserId,
        string? entityType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.AuditLogs
            .AsNoTracking()
            .Include(log => log.ActorUser)
            .AsQueryable();

        if (patientProfileId.HasValue)
        {
            query = query.Where(log => log.PatientProfileId == patientProfileId.Value);
        }

        if (actorUserId.HasValue)
        {
            query = query.Where(log => log.ActorUserId == actorUserId.Value);
        }

        if (!string.IsNullOrWhiteSpace(entityType))
        {
            var normalizedType = entityType.Trim();
            query = query.Where(log => log.EntityType == normalizedType);
        }

        var orderedQuery = query.OrderByDescending(log => log.OccurredAtUtc);

        var totalCount = await orderedQuery.CountAsync(cancellationToken);

        var items = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}