using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class PrescriptionRepository : IPrescriptionRepository
{
    private readonly MediCareDbContext _dbContext;

    public PrescriptionRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<Prescription?> GetByIdAsync(
        Guid prescriptionId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Prescriptions
            .Include(p => p.Items)
            .Include(p => p.MedicalRecord)
            .FirstOrDefaultAsync(p => p.Id == prescriptionId, cancellationToken);
    }

    public Task<Prescription?> GetDetailedByIdAsync(
        Guid prescriptionId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Prescriptions
            .AsNoTracking()
            .Include(p => p.Items)
            .Include(p => p.CreatedByDoctor)
                .ThenInclude(d => d.User)
            .Include(p => p.MedicalRecord)
                .ThenInclude(r => r.Patient)
                    .ThenInclude(pt => pt.User)
            .FirstOrDefaultAsync(p => p.Id == prescriptionId, cancellationToken);
    }

    public async Task<IReadOnlyList<Prescription>> GetByMedicalRecordIdAsync(
        Guid medicalRecordId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Prescriptions
            .AsNoTracking()
            .Where(p => p.MedicalRecordId == medicalRecordId)
            .Include(p => p.Items)
            .Include(p => p.CreatedByDoctor)
                .ThenInclude(d => d.User)
            .OrderByDescending(p => p.Version)
            .ThenByDescending(p => p.CreatedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<Prescription> Items, int TotalCount)> GetForPatientAsync(
        Guid patientProfileId,
        PrescriptionStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Prescriptions
            .AsNoTracking()
            .Where(p => p.MedicalRecord.PatientProfileId == patientProfileId);

        if (status.HasValue)
        {
            query = query.Where(p => p.Status == status.Value);
        }

        var orderedQuery = query
            .Include(p => p.Items)
            .Include(p => p.CreatedByDoctor)
                .ThenInclude(d => d.User)
            .Include(p => p.MedicalRecord)
                .ThenInclude(r => r.Patient)
                    .ThenInclude(pt => pt.User)
            .OrderByDescending(p => p.CreatedAtUtc);

        var totalCount = await orderedQuery.CountAsync(cancellationToken);

        var items = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<Prescription> Items, int TotalCount)> GetForDoctorAsync(
        Guid doctorProfileId,
        Guid? patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Prescriptions
            .AsNoTracking()
            .Where(p => p.CreatedByDoctorId == doctorProfileId);

        if (patientProfileId.HasValue)
        {
            query = query.Where(p => p.MedicalRecord.PatientProfileId == patientProfileId.Value);
        }

        var orderedQuery = query
            .Include(p => p.Items)
            .Include(p => p.CreatedByDoctor)
                .ThenInclude(d => d.User)
            .Include(p => p.MedicalRecord)
                .ThenInclude(r => r.Patient)
                    .ThenInclude(pt => pt.User)
            .OrderByDescending(p => p.CreatedAtUtc);

        var totalCount = await orderedQuery.CountAsync(cancellationToken);

        var items = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task AddAsync(
        Prescription prescription,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.Prescriptions.AddAsync(prescription, cancellationToken);
    }
}