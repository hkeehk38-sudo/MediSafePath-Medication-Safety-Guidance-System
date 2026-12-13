using System.Linq.Expressions;
using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class AdminManagementRepository : IAdminManagementRepository
{
    private readonly MediCareDbContext _dbContext;

    public AdminManagementRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }


    private static Expression<Func<PatientProfile, AdminPatientRow>> PatientRow(
        DateTime nowUtc)
    {
        return p => new AdminPatientRow
        {
            PatientProfileId = p.Id,
            UserId = p.UserId,
            FullName = p.User.FullName,
            Email = p.User.Email,
            PhoneNumber = p.User.PhoneNumber,
            EmailConfirmed = p.User.EmailConfirmed,
            IsActive = p.User.IsActive,
            RegisteredAtUtc = p.User.CreatedAtUtc,
            DateOfBirth = p.DateOfBirth,
            Gender = p.Gender,
            TotalAppointments = p.Appointments.Count(),
            UpcomingActiveAppointments = p.Appointments.Count(a =>
                (a.Status == AppointmentStatus.Pending ||
                 a.Status == AppointmentStatus.Confirmed) &&
                a.StartUtc > nowUtc)
        };
    }

    public async Task<(IReadOnlyList<AdminPatientRow> Items, int TotalCount)>
        SearchPatientsAsync(
            bool? isActive,
            string? keyword,
            int page,
            int pageSize,
            DateTime nowUtc,
            CancellationToken cancellationToken = default)
    {
        var query = _dbContext.PatientProfiles.AsNoTracking().AsQueryable();

        if (isActive.HasValue)
        {
            query = query.Where(p => p.User.IsActive == isActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var term = keyword.Trim();

            query = query.Where(p =>
                p.User.FullName.Contains(term) ||
                (p.User.Email ?? "").Contains(term) ||
                (p.User.PhoneNumber ?? "").Contains(term));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(p => p.User.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(PatientRow(nowUtc))
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public Task<AdminPatientRow?> GetPatientAsync(
        Guid patientProfileId,
        DateTime nowUtc,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PatientProfiles
            .AsNoTracking()
            .Where(p => p.Id == patientProfileId)
            .Select(PatientRow(nowUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<PatientProfile?> GetPatientForUpdateAsync(
        Guid patientProfileId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PatientProfiles
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == patientProfileId, cancellationToken);
    }


    private static readonly Expression<Func<Specialization, AdminSpecializationRow>>
        SpecializationRow = s => new AdminSpecializationRow
        {
            Id = s.Id,
            Name = s.Name,
            Description = s.Description,
            IsActive = s.IsActive,
            DoctorsCount = s.Doctors.Count()
        };

    public async Task<IReadOnlyList<AdminSpecializationRow>> GetSpecializationsAsync(
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Specializations.AsNoTracking().AsQueryable();

        if (!includeInactive)
        {
            query = query.Where(s => s.IsActive);
        }

        return await query
            .OrderBy(s => s.Name)
            .Select(SpecializationRow)
            .ToListAsync(cancellationToken);
    }

    public Task<AdminSpecializationRow?> GetSpecializationRowAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Specializations
            .AsNoTracking()
            .Where(s => s.Id == specializationId)
            .Select(SpecializationRow)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<Specialization?> GetSpecializationForUpdateAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Specializations
            .FirstOrDefaultAsync(s => s.Id == specializationId, cancellationToken);
    }

    public Task<bool> SpecializationNameExistsAsync(
        string name,
        Guid? excludeId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Specializations.AnyAsync(
            s => s.Name == name &&
                 (excludeId == null || s.Id != excludeId),
            cancellationToken);
    }

    public Task<int> CountDoctorsUsingSpecializationAsync(
        Guid specializationId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DoctorSpecializations.CountAsync(
            ds => ds.SpecializationId == specializationId,
            cancellationToken);
    }

    public async Task AddSpecializationAsync(
        Specialization specialization,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.Specializations.AddAsync(
            specialization,
            cancellationToken);
    }

    public void RemoveSpecialization(Specialization specialization)
    {
        _dbContext.Specializations.Remove(specialization);
    }


    public async Task<IReadOnlyList<ClinicSetting>> GetSettingsForUpdateAsync(
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.ClinicSettings.ToListAsync(cancellationToken);
    }

    public async Task AddSettingAsync(
        ClinicSetting setting,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.ClinicSettings.AddAsync(setting, cancellationToken);
    }

    // ================= كل المواعيد =================

    public async Task<(IReadOnlyList<AdminAppointmentRow> Items, int TotalCount)>
        SearchAppointmentsAsync(
            DateTime? fromUtc,
            DateTime? toUtcExclusive,
            Guid? doctorProfileId,
            Guid? patientProfileId,
            AppointmentStatus? status,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Appointments.AsNoTracking().AsQueryable();

        if (fromUtc.HasValue)
        {
            query = query.Where(a => a.StartUtc >= fromUtc.Value);
        }

        if (toUtcExclusive.HasValue)
        {
            query = query.Where(a => a.StartUtc < toUtcExclusive.Value);
        }

        if (doctorProfileId.HasValue)
        {
            query = query.Where(a => a.DoctorProfileId == doctorProfileId.Value);
        }

        if (patientProfileId.HasValue)
        {
            query = query.Where(a => a.PatientProfileId == patientProfileId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(a => a.Status == status.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(a => a.StartUtc)
            .ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(a => new AdminAppointmentRow
            {
                Id = a.Id,
                StartUtc = a.StartUtc,
                EndUtc = a.EndUtc,
                Status = a.Status,
                FeeSnapshot = a.FeeSnapshot,
                CreatedAtUtc = a.CreatedAtUtc,
                PreviousAppointmentId = a.PreviousAppointmentId,
                DoctorProfileId = a.DoctorProfileId,
                DoctorName = a.Doctor.User.FullName,
                DoctorCity = a.Doctor.City,
                PatientProfileId = a.PatientProfileId,
                PatientName = a.Patient.User.FullName,
                PatientPhone = a.Patient.User.PhoneNumber
            })
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }
}