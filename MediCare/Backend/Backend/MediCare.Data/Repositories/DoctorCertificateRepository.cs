using MediCare.Data.Entities;
using MediCare.Data.Persistence;
using MediCare.Data.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace MediCare.Data.Repositories;

public sealed class DoctorCertificateRepository : IDoctorCertificateRepository
{
    private readonly MediCareDbContext _dbContext;

    public DoctorCertificateRepository(MediCareDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<DoctorCertificate?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return _dbContext.DoctorCertificates
            .Include(c => c.Doctor)
                .ThenInclude(d => d.User)
            .Include(c => c.ReviewedByUser)
            .FirstOrDefaultAsync(
                c => c.Id == id && !c.IsDeleted,
                cancellationToken);
    }

    public async Task<IReadOnlyList<DoctorCertificate>> GetByDoctorProfileIdAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default)
    {
        return await _dbContext.DoctorCertificates
            .AsNoTracking()
            .Include(c => c.Doctor)
                .ThenInclude(d => d.User)
            .Include(c => c.ReviewedByUser)
            .Where(c => c.DoctorProfileId == doctorProfileId && !c.IsDeleted)
            .OrderByDescending(c => c.UploadedAtUtc)
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        DoctorCertificate certificate,
        CancellationToken cancellationToken = default)
    {
        await _dbContext.DoctorCertificates.AddAsync(
            certificate,
            cancellationToken);
    }
}
