using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class ReportRepository : IReportRepository
{
    private readonly MediCareDbContext _dbContext;

    public ReportRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private static IQueryable<Appointment> FilterRange(
        IQueryable<Appointment> query,
        DateTime? fromUtc,
        DateTime? toUtcExclusive)
    {
        if (fromUtc.HasValue)
        {
            query = query.Where(a => a.StartUtc >= fromUtc.Value);
        }

        if (toUtcExclusive.HasValue)
        {
            query = query.Where(a => a.StartUtc < toUtcExclusive.Value);
        }

        return query;
    }

    public async Task<IReadOnlyList<StatusCountRow>> GetStatusCountsAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        CancellationToken cancellationToken = default)
    {
        var rows = await FilterRange(
                _dbContext.Appointments.AsNoTracking(),
                fromUtc,
                toUtcExclusive)
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new StatusCountRow(r.Status, r.Count)).ToList();
    }

    public async Task<decimal> GetExpectedRevenueAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        CancellationToken cancellationToken = default)
    {
        var total = await FilterRange(
                _dbContext.Appointments.AsNoTracking(),
                fromUtc,
                toUtcExclusive)
            .Where(a => a.Status == AppointmentStatus.Completed)
            .SumAsync(a => (decimal?)a.FeeSnapshot, cancellationToken);

        return total ?? 0m;
    }

    public async Task<PeopleCountsRow> GetPeopleCountsAsync(
        CancellationToken cancellationToken = default)
    {
        var totalPatients = await _dbContext.PatientProfiles
            .CountAsync(cancellationToken);

        var activePatients = await _dbContext.PatientProfiles
            .CountAsync(p => p.User.IsActive, cancellationToken);

        var approvedDoctors = await _dbContext.DoctorProfiles
            .CountAsync(
                d => d.ApprovalStatus == DoctorApprovalStatus.Approved,
                cancellationToken);

        var pendingDoctors = await _dbContext.DoctorProfiles
            .CountAsync(
                d => d.ApprovalStatus == DoctorApprovalStatus.PendingApproval,
                cancellationToken);

        return new PeopleCountsRow(
            totalPatients,
            activePatients,
            approvedDoctors,
            pendingDoctors);
    }

    public async Task<IReadOnlyList<AppointmentTimeRow>> GetAppointmentTimesAsync(
        DateTime fromUtc,
        DateTime toUtcExclusive,
        CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.Appointments
            .AsNoTracking()
            .Where(a => a.StartUtc >= fromUtc && a.StartUtc < toUtcExclusive)
            .Select(a => new { a.StartUtc, a.Status, a.FeeSnapshot })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new AppointmentTimeRow(r.StartUtc, r.Status, r.FeeSnapshot))
            .ToList();
    }

    public async Task<IReadOnlyList<TopDoctorRow>> GetTopDoctorsAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await FilterRange(
                _dbContext.Appointments
                    .AsNoTracking()
                    .Where(a => a.Status == AppointmentStatus.Completed),
                fromUtc,
                toUtcExclusive)
            .GroupBy(a => new
            {
                a.DoctorProfileId,
                a.Doctor.User.FullName,
                a.Doctor.City
            })
            .Select(g => new
            {
                g.Key.DoctorProfileId,
                g.Key.FullName,
                g.Key.City,
                Count = g.Count(),
                Revenue = g.Sum(x => x.FeeSnapshot)
            })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.FullName)
            .Take(take)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new TopDoctorRow(
                r.DoctorProfileId,
                r.FullName,
                r.City,
                r.Count,
                r.Revenue))
            .ToList();
    }

    public async Task<IReadOnlyList<TopSpecializationRow>> GetTopSpecializationsAsync(
        DateTime? fromUtc,
        DateTime? toUtcExclusive,
        int take,
        CancellationToken cancellationToken = default)
    {
        var rows = await FilterRange(
                _dbContext.Appointments
                    .AsNoTracking()
                    .Where(a => a.Status == AppointmentStatus.Completed),
                fromUtc,
                toUtcExclusive)
            .SelectMany(a => a.Doctor.Specializations.Select(ds => new
            {
                ds.SpecializationId,
                ds.Specialization.Name
            }))
            .GroupBy(x => new { x.SpecializationId, x.Name })
            .Select(g => new
            {
                g.Key.SpecializationId,
                g.Key.Name,
                Count = g.Count()
            })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Name)
            .Take(take)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new TopSpecializationRow(
                r.SpecializationId,
                r.Name,
                r.Count))
            .ToList();
    }

    public async Task<IReadOnlyList<PatientDemographicRow>> GetPatientDemographicsAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await _dbContext.PatientProfiles
            .AsNoTracking()
            .Select(p => new { p.DateOfBirth, p.User.CreatedAtUtc })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new PatientDemographicRow(r.DateOfBirth, r.CreatedAtUtc))
            .ToList();
    }
}