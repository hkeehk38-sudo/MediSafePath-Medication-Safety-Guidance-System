using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class NotificationRepository : INotificationRepository
{
    private readonly MediCareDbContext _dbContext;

    public NotificationRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private IQueryable<Notification> InboxOf(Guid userId)
    {
        return _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId &&
                        n.Channel == NotificationChannel.InApp);
    }

    public async Task<(IReadOnlyList<Notification> Items, int TotalCount)>
        GetForUserAsync(
            Guid userId,
            bool unreadOnly,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = InboxOf(userId);

        if (unreadOnly)
        {
            query = query.Where(n => n.ReadAtUtc == null);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<int> CountUnreadAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return InboxOf(userId)
            .CountAsync(n => n.ReadAtUtc == null, cancellationToken);
    }

    public async Task<bool> MarkAsReadAsync(
        Guid userId,
        Guid notificationId,
        DateTime readAtUtc,
        CancellationToken cancellationToken = default)
    {
        var exists = await InboxOf(userId)
            .AnyAsync(n => n.Id == notificationId, cancellationToken);

        if (!exists)
        {
            return false;
        }

        await _dbContext.Notifications
            .Where(n => n.Id == notificationId &&
                        n.UserId == userId &&
                        n.ReadAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    n => n.ReadAtUtc,
                    (DateTime?)readAtUtc),
                cancellationToken);

        return true;
    }

    public Task<int> MarkAllAsReadAsync(
        Guid userId,
        DateTime readAtUtc,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Notifications
            .Where(n => n.UserId == userId &&
                        n.Channel == NotificationChannel.InApp &&
                        n.ReadAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    n => n.ReadAtUtc,
                    (DateTime?)readAtUtc),
                cancellationToken);
    }
}