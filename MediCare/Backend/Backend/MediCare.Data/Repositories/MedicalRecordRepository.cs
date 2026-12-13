using MediCare.Data.Entities;
using MediCare.Data.Enums;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class MedicalRecordRepository : IMedicalRecordRepository
{
    private readonly MediCareDbContext _dbContext;

    public MedicalRecordRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<MedicalRecord?> GetByIdAsync(
        Guid recordId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.MedicalRecords
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Include(r => r.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(r => r.Id == recordId, cancellationToken);
    }

    public Task<MedicalRecord?> GetDetailedByIdAsync(
        Guid recordId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.MedicalRecords
            .AsNoTracking()
            .Include(r => r.Appointment)
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Include(r => r.Doctor)
                .ThenInclude(d => d.User)
            .Include(r => r.Revisions.OrderByDescending(rev => rev.RevisionNumber))
                .ThenInclude(rev => rev.EditedByUser)
            .Include(r => r.Prescriptions.OrderByDescending(p => p.Version))
                .ThenInclude(p => p.Items)
            .Include(r => r.Documents.Where(d => !d.IsDeleted))
            .FirstOrDefaultAsync(r => r.Id == recordId, cancellationToken);
    }

    public Task<MedicalRecord?> GetByAppointmentIdAsync(
        Guid appointmentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.MedicalRecords
            .FirstOrDefaultAsync(r => r.AppointmentId == appointmentId, cancellationToken);
    }

    public async Task<(IReadOnlyList<MedicalRecord> Items, int TotalCount)> GetForPatientAsync(
        Guid patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.MedicalRecords
            .AsNoTracking()
            .Where(r => r.PatientProfileId == patientProfileId)
            .Include(r => r.Appointment)
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Include(r => r.Doctor)
                .ThenInclude(d => d.User)
            .OrderByDescending(r => r.CreatedAtUtc);

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<MedicalRecord> Items, int TotalCount)> GetForDoctorAsync(
        Guid doctorProfileId,
        Guid? patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.MedicalRecords
            .AsNoTracking()
            .Where(r => r.DoctorProfileId == doctorProfileId);

        if (patientProfileId.HasValue)
        {
            query = query.Where(r => r.PatientProfileId == patientProfileId.Value);
        }

        var orderedQuery = query
            .Include(r => r.Appointment)
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Include(r => r.Doctor)
                .ThenInclude(d => d.User)
            .OrderByDescending(r => r.CreatedAtUtc);

        var totalCount = await orderedQuery.CountAsync(cancellationToken);

        var items = await orderedQuery
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<bool> HasDoctorPatientRelationshipAsync(
        Guid doctorProfileId,
        Guid patientProfileId,
        CancellationToken cancellationToken = default)
    {
        var hasAppointment = await _dbContext.Appointments.AnyAsync(
            a => a.DoctorProfileId == doctorProfileId &&
                 a.PatientProfileId == patientProfileId &&
                 (a.Status == AppointmentStatus.Confirmed ||
                  a.Status == AppointmentStatus.Completed),
            cancellationToken);

        if (hasAppointment)
        {
            return true;
        }

        return await _dbContext.MedicalRecords.AnyAsync(
            r => r.DoctorProfileId == doctorProfileId &&
                 r.PatientProfileId == patientProfileId,
            cancellationToken);
    }

    public async Task AddAsync(
        MedicalRecord record,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.MedicalRecords.AddAsync(record, cancellationToken);
    }

    public async Task AddRevisionAsync(
        MedicalRecordRevision revision,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.MedicalRecordRevisions.AddAsync(revision, cancellationToken);
    }
}