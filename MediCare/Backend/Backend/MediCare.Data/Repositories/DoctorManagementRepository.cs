using MediCare.Data.Entities;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class DoctorManagementRepository : IDoctorManagementRepository
{
    private readonly MediCareDbContext _dbContext;

    public DoctorManagementRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private IQueryable<DoctorProfile> WithDetails()
    {
        return _dbContext.DoctorProfiles
            .Include(d => d.User)
            .Include(d => d.Specializations)
                .ThenInclude(link => link.Specialization);
    }

    public Task<DoctorProfile?> GetForUpdateByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return WithDetails()
            .FirstOrDefaultAsync(d => d.UserId == userId, cancellationToken);
    }

    public Task<DoctorProfile?> GetForUpdateByIdAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default)
    {
        return WithDetails()
            .FirstOrDefaultAsync(d => d.Id == doctorProfileId, cancellationToken);
    }

    public async Task<IReadOnlyList<Specialization>> GetSpecializationsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.Specializations
            .AsNoTracking()
            .Where(s => ids.Contains(s.Id))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> LicenseNumberExistsAsync(
        string licenseNumber,
        Guid excludeDoctorProfileId,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DoctorProfiles.AnyAsync(
            d => d.LicenseNumber == licenseNumber &&
                 d.Id != excludeDoctorProfileId,
            cancellationToken);
    }

    public void RemoveSpecializationLinks(IEnumerable<DoctorSpecialization> links)
    {
        _dbContext.Set<DoctorSpecialization>().RemoveRange(links);
    }
}