using System.ComponentModel.DataAnnotations;

namespace MediCare.Services.DTOs;

public sealed record PatientProfileDto(
    Guid PatientProfileId,
    string FullName,
    string Email,
    string? PhoneNumber,
    DateOnly? DateOfBirth,
    string? Gender,
    string? Address,
    string? EmergencyContact,
    string? MedicalHistorySummary,
    bool EmailConfirmed,
    DateTime RegisteredAtUtc);

public sealed class UpdatePatientProfileRequest
{
    [Required]
    [StringLength(160, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(30, MinimumLength = 5)]
    public string PhoneNumber { get; set; } = string.Empty;

    public DateOnly? DateOfBirth { get; set; }

    [StringLength(30)]
    public string? Gender { get; set; }

    [StringLength(200)]
    public string? Address { get; set; }

    [StringLength(120)]
    public string? EmergencyContact { get; set; }

    [StringLength(2000)]
    public string? MedicalHistorySummary { get; set; }
}

public sealed record PatientAllergyDto(
    Guid Id,
    string Allergen,
    string? Reaction,
    string? Notes,
    bool IsActive,
    DateTime RecordedAtUtc,
    DateTime? ConfirmedAtUtc);

public class SaveAllergyRequest
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string Allergen { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Reaction { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}

public sealed class UpdateAllergyRequest : SaveAllergyRequest
{
    public bool IsActive { get; set; } = true;
}

public sealed record DoctorAllergyBriefDto(
    string Allergen,
    string? Reaction,
    bool ConfirmedByDoctor);

public sealed record DoctorPatientSummaryDto(
    Guid PatientProfileId,
    string FullName,
    int? Age,
    string? Gender,
    string? MedicalHistorySummary,
    IReadOnlyList<DoctorAllergyBriefDto> Allergies);