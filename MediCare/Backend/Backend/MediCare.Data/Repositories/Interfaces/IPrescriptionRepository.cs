using MediCare.Data.Entities;
using MediCare.Data.Enums;

namespace MediCare.Data.Repositories.Interfaces;

public interface IPrescriptionRepository
{
    Task<Prescription?> GetByIdAsync(
        Guid prescriptionId,
        CancellationToken cancellationToken = default);

    Task<Prescription?> GetDetailedByIdAsync(
        Guid prescriptionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Prescription>> GetByMedicalRecordIdAsync(
        Guid medicalRecordId,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Prescription> Items, int TotalCount)> GetForPatientAsync(
        Guid patientProfileId,
        PrescriptionStatus? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<Prescription> Items, int TotalCount)> GetForDoctorAsync(
        Guid doctorProfileId,
        Guid? patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Prescription prescription,
        CancellationToken cancellationToken = default);
}