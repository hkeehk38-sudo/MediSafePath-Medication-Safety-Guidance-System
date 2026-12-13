using MediCare.Data.Entities;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class PatientManagementRepository : IPatientManagementRepository
{
    private readonly MediCareDbContext _dbContext;

    public PatientManagementRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<PatientProfile?> GetProfileForUpdateAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PatientProfiles
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<PatientAllergy>> GetAllergiesAsync(
        Guid patientProfileId,
        bool includeInactive,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Set<PatientAllergy>()
            .AsNoTracking()
            .Where(a => a.PatientProfileId == patientProfileId);

        if (!includeInactive)
        {
            query = query.Where(a => a.IsActive);
        }

        return await query
            .OrderByDescending(a => a.IsActive)
            .ThenBy(a => a.Allergen)
            .ToListAsync(cancellationToken);
    }

    public Task<PatientAllergy?> GetAllergyForUpdateAsync(
        Guid patientProfileId,
        Guid allergyId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Set<PatientAllergy>()
            .FirstOrDefaultAsync(
                a => a.Id == allergyId && a.PatientProfileId == patientProfileId,
                cancellationToken);
    }

    public Task<bool> ActiveAllergyExistsAsync(
        Guid patientProfileId,
        string allergen,
        Guid? excludeAllergyId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.Set<PatientAllergy>().AnyAsync(
            a => a.PatientProfileId == patientProfileId &&
                 a.IsActive &&
                 a.Allergen == allergen &&
                 (excludeAllergyId == null || a.Id != excludeAllergyId),
            cancellationToken);
    }

    public async Task AddAllergyAsync(
        PatientAllergy allergy,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.Set<PatientAllergy>().AddAsync(allergy, cancellationToken);
    }

    public Task<PatientSummaryRow?> GetSummaryRowAsync(
        Guid patientProfileId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.PatientProfiles
            .AsNoTracking()
            .Where(p => p.Id == patientProfileId)
            .Select(p => new PatientSummaryRow
            {
                PatientProfileId = p.Id,
                FullName = p.User.FullName,
                DateOfBirth = p.DateOfBirth,
                Gender = p.Gender,
                MedicalHistorySummary = p.MedicalHistorySummary
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}