using System.Linq.Expressions;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class AppointmentQueryRepository : IAppointmentQueryRepository
{
    private readonly MediCareDbContext _dbContext;

    public AppointmentQueryRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private static readonly Expression<Func<Appointment, AppointmentListRow>> ToRow =
        a => new AppointmentListRow
        {
            Id = a.Id,
            DoctorProfileId = a.DoctorProfileId,
            PatientProfileId = a.PatientProfileId,
            DoctorName = a.Doctor.User.FullName,
            PatientName = a.Patient.User.FullName,
            StartUtc = a.StartUtc,
            EndUtc = a.EndUtc,
            Status = a.Status,
            FeeSnapshot = a.FeeSnapshot,
            Reason = a.Reason,
            DecisionReason = a.DecisionReason
        };

    public async Task<(IReadOnlyList<AppointmentListRow> Items, int TotalCount)> SearchAsync(
        Guid? doctorProfileId,
        Guid? patientProfileId,
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        AppointmentStatus? status,
        AppointmentListScope scope,
        DateTime nowUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Appointments.AsNoTracking().AsQueryable();

        if (doctorProfileId.HasValue)
        {
            query = query.Where(a => a.DoctorProfileId == doctorProfileId.Value);
        }

        if (patientProfileId.HasValue)
        {
            query = query.Where(a => a.PatientProfileId == patientProfileId.Value);
        }

        if (fromUtc.HasValue)
        {
            query = query.Where(a => a.StartUtc >= fromUtc.Value);
        }

        if (toUtcExclusive.HasValue)
        {
            query = query.Where(a => a.StartUtc < toUtcExclusive.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        if (scope == AppointmentListScope.Upcoming)
        {
            query = query.Where(a =>
                (a.Status == AppointmentStatus.Pending ||
                 a.Status == AppointmentStatus.Confirmed) &&
                a.EndUtc > nowUtc);
        }
        else if (scope == AppointmentListScope.Past)
        {
            query = query.Where(a =>
                !((a.Status == AppointmentStatus.Pending ||
                   a.Status == AppointmentStatus.Confirmed) &&
                  a.EndUtc > nowUtc));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var ordered = scope == AppointmentListScope.Upcoming
            ? query.OrderBy(a => a.StartUtc).ThenBy(a => a.Id)
            : query.OrderByDescending(a => a.StartUtc).ThenBy(a => a.Id);

        var items = await ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(ToRow)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<IReadOnlyList<AppointmentListRow>> GetDoctorRangeAsync(
        Guid doctorProfileId,
        DateTime fromUtc,
        DateTime toUtcExclusive,
        AppointmentStatus? status,
        int maxItems,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.DoctorProfileId == doctorProfileId &&
                        a.StartUtc >= fromUtc &&
                        a.StartUtc < toUtcExclusive);

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        return await query
            .OrderBy(a => a.StartUtc)
            .ThenBy(a => a.Id)
            .Take(maxItems)
            .Select(ToRow)
            .ToListAsync(cancellationToken);
    }
}