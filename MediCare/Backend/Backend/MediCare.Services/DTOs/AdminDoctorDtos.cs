using System.ComponentModel.DataAnnotations;

namespace MediCare.Services.DTOs.Admin;

public sealed record AdminDoctorDto(
    Guid DoctorProfileId,
    Guid UserId,
    string FullName,
    string? Email,
    string? PhoneNumber,
    bool EmailConfirmed,
    bool IsUserActive,
    DateTime RegisteredAtUtc,
    string LicenseNumber,
    string City,
    string Bio,
    decimal ConsultationFee,
    short SlotMinutes,
    string ApprovalStatus,
    bool IsListed,
    IReadOnlyList<string> Specializations);

public sealed record DoctorStatusChangeResultDto(
    Guid DoctorProfileId,
    string ApprovalStatus,
    bool IsListed,
    int FutureActiveAppointments);

public sealed class DoctorDecisionRequest
{
    [Required]
    [StringLength(300, MinimumLength = 3)]
    public string Reason { get; init; } = string.Empty;
}