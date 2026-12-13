using MediCare.Data.Entities;

namespace MediCare.Data.Repositories.Interfaces;

public interface IDoctorCertificateRepository
{
    Task<DoctorCertificate?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DoctorCertificate>> GetByDoctorProfileIdAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        DoctorCertificate certificate,
        CancellationToken cancellationToken = default);
}
