using MediCare.Data.Entities;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class MedicalDocumentRepository : IMedicalDocumentRepository
{
    private readonly MediCareDbContext _dbContext;

    public MedicalDocumentRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<MedicalDocument?> GetByIdAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.MedicalDocuments
            .Include(d => d.UploadedByUser)
            .FirstOrDefaultAsync(
                d => d.Id == documentId && !d.IsDeleted,
                cancellationToken);
    }

    public async Task<IReadOnlyList<MedicalDocument>> GetForPatientAsync(
        Guid patientProfileId,
        Guid? medicalRecordId,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.MedicalDocuments
            .AsNoTracking()
            .Where(d => d.PatientProfileId == patientProfileId && !d.IsDeleted);

        if (medicalRecordId.HasValue)
        {
            query = query.Where(d => d.MedicalRecordId == medicalRecordId.Value);
        }

        return await query
            .Include(d => d.UploadedByUser)
            .OrderByDescending(d => d.UploadedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        MedicalDocument document,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.MedicalDocuments.AddAsync(document, cancellationToken);
    }
}