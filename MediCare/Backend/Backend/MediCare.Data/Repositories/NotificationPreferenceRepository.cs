using MediCare.Data.Entities;
using MediCare.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public interface INotificationPreferenceRepository
{
    Task<NotificationPreference?> GetForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        NotificationPreference preference,
        CancellationToken cancellationToken = default);

    Task<string?> GetPhoneNumberAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}

public sealed class NotificationPreferenceRepository : INotificationPreferenceRepository
{
    private readonly MediCareDbContext _dbContext;

    public NotificationPreferenceRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<NotificationPreference?> GetForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.NotificationPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public async Task AddAsync(
        NotificationPreference preference,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.NotificationPreferences.AddAsync(preference, cancellationToken);
    }

    public Task<string?> GetPhoneNumberAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => u.PhoneNumber)
            .FirstOrDefaultAsync(cancellationToken);
    }
}