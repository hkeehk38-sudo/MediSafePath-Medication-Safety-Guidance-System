using MediCare.Data.Entities;

namespace MediCare.Data.Repositories.Interfaces;

public interface IDoctorManagementRepository
{
    Task<DoctorProfile?> GetForUpdateByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<DoctorProfile?> GetForUpdateByIdAsync(
        Guid doctorProfileId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Specialization>> GetSpecializationsByIdsAsync(
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken = default);

    Task<bool> LicenseNumberExistsAsync(
        string licenseNumber,
        Guid excludeDoctorProfileId,
        CancellationToken cancellationToken = default);

    void RemoveSpecializationLinks(IEnumerable<DoctorSpecialization> links);
}