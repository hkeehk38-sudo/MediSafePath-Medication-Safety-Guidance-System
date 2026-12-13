using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed record ReminderCandidateRow(
    Guid AppointmentId,
    Guid PatientUserId,
    DateTime StartUtc);

public sealed class OutboxSendData
{
    public Guid NotificationId { get; init; }
    public string Type { get; init; } = string.Empty;
    public string DedupKey { get; init; } = string.Empty;
    public int Attempts { get; init; }
    public Guid UserId { get; init; }
    public string? Email { get; init; }
    public string FullName { get; init; } = string.Empty;
    public bool UserIsActive { get; init; }
    public bool EmailEnabled { get; init; } = true;
    public Guid? AppointmentId { get; init; }
    public AppointmentStatus? AppointmentCurrentStatus { get; init; }
    public DateTime? AppointmentStartUtc { get; init; }
    public Guid? DoctorUserId { get; init; }
    public string? DoctorName { get; init; }
    public string? PatientName { get; init; }
}

public sealed record OutboxStatusCountRow(NotificationStatus Status, int Count);

public sealed record OutboxFailedRow(
    Guid Id,
    string Type,
    int Attempts,
    string? LastError,
    DateTime CreatedAtUtc);

public interface INotificationOutboxRepository
{
    Task<IReadOnlyList<ReminderCandidateRow>> GetReminderCandidatesAsync(
        DateTime fromStartUtc, DateTime toStartUtc, DateTime nowUtc, int max,
        CancellationToken cancellationToken = default);

    Task<HashSet<string>> GetExistingDedupKeysAsync(
        IReadOnlyList<string> keys,
        CancellationToken cancellationToken = default);

    Task AddAsync(Notification notification, CancellationToken cancellationToken = default);

    void ClearTracking();

    Task<IReadOnlyList<Guid>> GetDueIdsAsync(
        DateTime nowUtc, int take, CancellationToken cancellationToken = default);

    Task<bool> TryClaimAsync(
        Guid id, DateTime nowUtc, DateTime lockUntilUtc,
        CancellationToken cancellationToken = default);

    Task<OutboxSendData?> GetForSendingAsync(
        Guid id, CancellationToken cancellationToken = default);

    Task MarkSentAsync(Guid id, DateTime sentAtUtc, CancellationToken cancellationToken = default);

    Task MarkRetryAsync(
        Guid id, int attempts, DateTime nextAttemptUtc, string error,
        CancellationToken cancellationToken = default);

    Task MarkFailedAsync(
        Guid id, int attempts, string error,
        CancellationToken cancellationToken = default);

    Task MarkCancelledAsync(
        Guid id, string reason, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OutboxStatusCountRow>> GetStatusCountsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OutboxFailedRow>> GetRecentFailedAsync(
        int take, CancellationToken cancellationToken = default);

    Task<bool> RequeueFailedAsync(
        Guid id, DateTime nowUtc, CancellationToken cancellationToken = default);
}

public sealed class NotificationOutboxRepository : INotificationOutboxRepository
{
    private readonly MediCareDbContext _dbContext;

    public NotificationOutboxRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private sealed record AppointmentSnapshot(
        AppointmentStatus Status,
        DateTime StartUtc,
        Guid DoctorUserId,
        string DoctorName,
        string PatientName);

    public async Task<IReadOnlyList<ReminderCandidateRow>> GetReminderCandidatesAsync(
        DateTime fromStartUtc,
        DateTime toStartUtc,
        DateTime nowUtc,
        int max,
        CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.Status == AppointmentStatus.Confirmed &&
                        a.StartUtc > nowUtc &&
                        a.StartUtc >= fromStartUtc &&
                        a.StartUtc <= toStartUtc)
            .OrderBy(a => a.StartUtc)
            .Take(max)
            .Select(a => new
            {
                a.Id,
                PatientUserId = a.Patient.UserId,
                a.StartUtc
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new ReminderCandidateRow(r.Id, r.PatientUserId, r.StartUtc))
            .ToList();
    }

    public async Task<HashSet<string>> GetExistingDedupKeysAsync(
        IReadOnlyList<string> keys,
        CancellationToken cancellationToken = default)
    {
        var list = keys.ToList();

        var found = await _dbContext.Notifications
            .AsNoTracking()
            .Where(n => list.Contains(n.DedupKey))
            .Select(n => n.DedupKey)
            .ToListAsync(cancellationToken);

        return found.ToHashSet();
    }

    public async Task AddAsync(
        Notification notification,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.Notifications.AddAsync(notification, cancellationToken);
    }

    public void ClearTracking()
    {
        _dbContext.ChangeTracker.Clear();
    }

    public async Task<IReadOnlyList<Guid>> GetDueIdsAsync(
        DateTime nowUtc,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.Channel == NotificationChannel.Email &&
                        ((n.Status == NotificationStatus.Pending &&
                          n.ScheduledAtUtc <= nowUtc) ||
                         (n.Status == NotificationStatus.Processing &&
                          n.LockedUntilUtc != null &&
                          n.LockedUntilUtc <= nowUtc)))
            .OrderBy(n => n.ScheduledAtUtc)
            .Select(n => n.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TryClaimAsync(
        Guid id,
        DateTime nowUtc,
        DateTime lockUntilUtc,
        CancellationToken cancellationToken = default)
    {
        var affected = await _dbContext.Notifications
            .Where(n => n.Id == id &&
                        n.Channel == NotificationChannel.Email &&
                        ((n.Status == NotificationStatus.Pending &&
                          n.ScheduledAtUtc <= nowUtc) ||
                         (n.Status == NotificationStatus.Processing &&
                          n.LockedUntilUtc != null &&
                          n.LockedUntilUtc <= nowUtc)))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.Status, NotificationStatus.Processing)
                    .SetProperty(n => n.LockedUntilUtc, (DateTime?)lockUntilUtc),
                cancellationToken);

        return affected == 1;
    }

    public async Task<OutboxSendData?> GetForSendingAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var notification = await _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.Id == id)
            .Select(n => new
            {
                n.Id,
                n.Type,
                n.DedupKey,
                n.Attempts,
                n.UserId,
                n.AppointmentId
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (notification is null)
        {
            return null;
        }

        var user = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Id == notification.UserId)
            .Select(u => new { u.Email, u.FullName, u.IsActive })
            .FirstOrDefaultAsync(cancellationToken);

        var emailEnabled = await _dbContext.NotificationPreferences
            .AsNoTracking()
            .Where(p => p.UserId == notification.UserId)
            .Select(p => (bool?)p.EmailEnabled)
            .FirstOrDefaultAsync(cancellationToken);

        AppointmentSnapshot? appointment = null;

        if (notification.AppointmentId.HasValue)
        {
            var appointmentId = notification.AppointmentId.Value;

            appointment = await _dbContext.Appointments
                .AsNoTracking()
                .Where(a => a.Id == appointmentId)
                .Select(a => new AppointmentSnapshot(
                    a.Status,
                    a.StartUtc,
                    a.Doctor.UserId,
                    a.Doctor.User.FullName,
                    a.Patient.User.FullName))
                .FirstOrDefaultAsync(cancellationToken);
        }

        return new OutboxSendData
        {
            NotificationId = notification.Id,
            Type = notification.Type,
            DedupKey = notification.DedupKey,
            Attempts = notification.Attempts,
            UserId = notification.UserId,
            Email = user?.Email,
            FullName = user?.FullName ?? string.Empty,
            UserIsActive = user?.IsActive ?? false,
            EmailEnabled = emailEnabled ?? true,  
            AppointmentId = notification.AppointmentId,
            AppointmentCurrentStatus = appointment?.Status,
            AppointmentStartUtc = appointment?.StartUtc,
            DoctorUserId = appointment?.DoctorUserId,
            DoctorName = appointment?.DoctorName,
            PatientName = appointment?.PatientName
        };
    }

    public Task MarkSentAsync(
        Guid id,
        DateTime sentAtUtc,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Notifications
            .Where(n => n.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.Status, NotificationStatus.Sent)
                    .SetProperty(n => n.SentAtUtc, (DateTime?)sentAtUtc)
                    .SetProperty(n => n.Attempts, n => n.Attempts + 1)
                    .SetProperty(n => n.LockedUntilUtc, (DateTime?)null)
                    .SetProperty(n => n.LastError, (string?)null),
                cancellationToken);
    }

    public Task MarkRetryAsync(
        Guid id,
        int attempts,
        DateTime nextAttemptUtc,
        string error,
        CancellationToken cancellationToken = default)
    {
        var safeError = Truncate(error);

        return _dbContext.Notifications
            .Where(n => n.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.Status, NotificationStatus.Pending)
                    .SetProperty(n => n.Attempts, attempts)
                    .SetProperty(n => n.ScheduledAtUtc, nextAttemptUtc)
                    .SetProperty(n => n.LockedUntilUtc, (DateTime?)null)
                    .SetProperty(n => n.LastError, (string?)safeError),
                cancellationToken);
    }

    public Task MarkFailedAsync(
        Guid id,
        int attempts,
        string error,
        CancellationToken cancellationToken = default)
    {
        var safeError = Truncate(error);

        return _dbContext.Notifications
            .Where(n => n.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.Status, NotificationStatus.Failed)
                    .SetProperty(n => n.Attempts, attempts)
                    .SetProperty(n => n.LockedUntilUtc, (DateTime?)null)
                    .SetProperty(n => n.LastError, (string?)safeError),
                cancellationToken);
    }

    public Task MarkCancelledAsync(
        Guid id,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var safeReason = Truncate(reason);

        return _dbContext.Notifications
            .Where(n => n.Id == id)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.Status, NotificationStatus.Cancelled)
                    .SetProperty(n => n.LockedUntilUtc, (DateTime?)null)
                    .SetProperty(n => n.LastError, (string?)safeReason),
                cancellationToken);
    }

    public async Task<IReadOnlyList<OutboxStatusCountRow>> GetStatusCountsAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.Channel == NotificationChannel.Email)
            .GroupBy(n => n.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new OutboxStatusCountRow(r.Status, r.Count)).ToList();
    }

    public async Task<IReadOnlyList<OutboxFailedRow>> GetRecentFailedAsync(
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.Channel == NotificationChannel.Email &&
                        n.Status == NotificationStatus.Failed)
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(take)
            .Select(n => new
            {
                n.Id,
                n.Type,
                n.Attempts,
                n.LastError,
                n.CreatedAtUtc
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new OutboxFailedRow(
                r.Id, r.Type, r.Attempts, r.LastError, r.CreatedAtUtc))
            .ToList();
    }

    public async Task<bool> RequeueFailedAsync(
        Guid id,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        var affected = await _dbContext.Notifications
            .Where(n => n.Id == id &&
                        n.Channel == NotificationChannel.Email &&
                        n.Status == NotificationStatus.Failed)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(n => n.Status, NotificationStatus.Pending)
                    .SetProperty(n => n.Attempts, 0)
                    .SetProperty(n => n.ScheduledAtUtc, nowUtc)
                    .SetProperty(n => n.LockedUntilUtc, (DateTime?)null)
                    .SetProperty(n => n.LastError, (string?)null),
                cancellationToken);

        return affected > 0;
    }

    private static string Truncate(string value) =>
        value.Length > 900 ? value[..900] : value;
}
