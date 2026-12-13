using MediCare.Data.Entities;

namespace MediCare.Data.Repositories.Interfaces;

public interface IMedicalDocumentRepository
{
    Task<MedicalDocument?> GetByIdAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MedicalDocument>> GetForPatientAsync(
        Guid patientProfileId,
        Guid? medicalRecordId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        MedicalDocument document,
        CancellationToken cancellationToken = default);
}