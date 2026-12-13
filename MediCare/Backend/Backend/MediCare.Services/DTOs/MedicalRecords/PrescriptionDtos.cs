using MediCare.Data.Enums;
using System.ComponentModel.DataAnnotations;

namespace MediCare.Services.DTOs.MedicalRecords;

public sealed record PrescriptionItemRequest(
    [Required , StringLength(150)]
    string MedicationName,
    [Required , StringLength(80)]
    string Dosage,
    [Required , StringLength(80)]
    string Frequency,
    [Range(1, 365)]
    short DurationDays,
    [StringLength(300)]
    string? Instructions);

public sealed record CreatePrescriptionRequest(
    Guid MedicalRecordId,
    [StringLength(300)]
    string? Instructions,
    IReadOnlyList<PrescriptionItemRequest> Items);

public sealed record SupersedePrescriptionRequest(
    string? Instructions,
    IReadOnlyList<PrescriptionItemRequest> Items);

public sealed record CancelPrescriptionRequest(
    string Reason);

public sealed record PrescriptionItemDto(
    Guid Id,
    string MedicationName,
    string Dosage,
    string Frequency,
    short DurationDays,
    string? Instructions);

public sealed record PrescriptionDto(
    Guid Id,
    Guid MedicalRecordId,
    Guid PatientProfileId,
    string PatientName,
    Guid CreatedByDoctorId,
    string DoctorName,
    Guid? SupersedesPrescriptionId,
    int Version,
    PrescriptionStatus Status,
    string? Instructions,
    string? CancellationReason,
    DateTime CreatedAtUtc,
    IReadOnlyList<PrescriptionItemDto> Items);