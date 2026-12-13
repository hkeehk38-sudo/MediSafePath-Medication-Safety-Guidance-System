using System.ComponentModel.DataAnnotations;

namespace MediCare.Services.DTOs.MedicalRecords;

public sealed record CreateMedicalRecordRequest(
    Guid AppointmentId,
    [Required]
    [StringLength(4000)]
    string Symptoms,
    [Required] 
    [StringLength(4000)]
    string Diagnosis,
    [Required]
    [StringLength(8000)]
    string TreatmentNotes);

public sealed record UpdateMedicalRecordRequest(
    [Required]
    [StringLength(4000)]
    string Symptoms,
    [Required]
    [StringLength(4000)]
    string Diagnosis,
    [Required]
    [StringLength(8000)]
    string TreatmentNotes);

public sealed record MedicalRecordRevisionDto(
    Guid Id,
    int RevisionNumber,
    string Symptoms,
    string Diagnosis,
    string TreatmentNotes,
    Guid EditedByUserId,
    string EditedByName,
    DateTime EditedAtUtc);

public sealed record MedicalRecordSummaryDto(
    Guid Id,
    Guid AppointmentId,
    Guid PatientProfileId,
    string PatientName,
    Guid DoctorProfileId,
    string DoctorName,
    string Diagnosis,
    int CurrentRevision,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc);

public sealed record MedicalRecordDetailsDto(
    Guid Id,
    Guid AppointmentId,
    Guid PatientProfileId,
    string PatientName,
    Guid DoctorProfileId,
    string DoctorName,
    string Symptoms,
    string Diagnosis,
    string TreatmentNotes,
    int CurrentRevision,
    DateTime CreatedAtUtc,
    DateTime? UpdatedAtUtc,
    IReadOnlyList<MedicalRecordRevisionDto> Revisions,
    IReadOnlyList<PrescriptionDto> Prescriptions,
    IReadOnlyList<MedicalDocumentDto> Documents);

public sealed record PagedResultDto<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize);