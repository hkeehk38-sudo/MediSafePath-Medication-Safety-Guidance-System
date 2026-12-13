using MediCare.Data.Entities;

namespace MediCare.Data.Repositories.Interfaces;

public interface IMedicalRecordRepository
{
    Task<MedicalRecord?> GetByIdAsync(
        Guid recordId,
        CancellationToken cancellationToken = default);

    Task<MedicalRecord?> GetDetailedByIdAsync(
        Guid recordId,
        CancellationToken cancellationToken = default);

    Task<MedicalRecord?> GetByAppointmentIdAsync(
        Guid appointmentId,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<MedicalRecord> Items, int TotalCount)> GetForPatientAsync(
        Guid patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<MedicalRecord> Items, int TotalCount)> GetForDoctorAsync(
        Guid doctorProfileId,
        Guid? patientProfileId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<bool> HasDoctorPatientRelationshipAsync(
        Guid doctorProfileId,
        Guid patientProfileId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        MedicalRecord record,
        CancellationToken cancellationToken = default);

    Task AddRevisionAsync(
        MedicalRecordRevision revision,
        CancellationToken cancellationToken = default);
}