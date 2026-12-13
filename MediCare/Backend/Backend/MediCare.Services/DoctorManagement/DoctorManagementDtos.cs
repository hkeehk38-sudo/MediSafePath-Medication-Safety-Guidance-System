using System.ComponentModel.DataAnnotations;

namespace MediCare.Services.DoctorManagement;

public sealed record DoctorSpecializationItemDto(
    Guid Id,
    string Name,
    bool IsActive);

public sealed record DoctorProfileDto(
    Guid DoctorProfileId,
    string FullName,
    string Email,
    string? PhoneNumber,
    string LicenseNumber,
    string City,
    string Bio,
    decimal ConsultationFee,
    short SlotMinutes,
    string ApprovalStatus,
    bool IsListed,
    IReadOnlyList<DoctorSpecializationItemDto> Specializations);

public class UpdateDoctorProfileRequest
{
    [Required]
    [StringLength(160, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(30, MinimumLength = 5)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required]
    [StringLength(80, MinimumLength = 2)]
    public string City { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? Bio { get; set; }

    [Range(0, 100000)]
    public decimal ConsultationFee { get; set; }

    [Required]
    [MinLength(1)]
    [MaxLength(10)]
    public List<Guid> SpecializationIds { get; set; } = new();
}

public sealed class AdminUpdateDoctorProfileRequest : UpdateDoctorProfileRequest
{
    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string LicenseNumber { get; set; } = string.Empty;
}