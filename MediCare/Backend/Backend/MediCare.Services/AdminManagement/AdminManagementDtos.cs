using System.ComponentModel.DataAnnotations;
using MediCare.Data.Enums;

namespace MediCare.Services.AdminManagement;


public sealed record AdminPatientDto(
    Guid PatientProfileId,
    Guid UserId,
    string FullName,
    string? Email,
    string? PhoneNumber,
    bool EmailConfirmed,
    bool IsActive,
    DateTime RegisteredAtUtc,
    DateOnly? DateOfBirth,
    string? Gender,
    int TotalAppointments,
    int UpcomingActiveAppointments);

public sealed record PatientActivationResultDto(
    Guid PatientProfileId,
    bool IsActive,
    int UpcomingActiveAppointments);

public sealed class PatientDeactivateRequest
{
    [Required]
    [StringLength(300, MinimumLength = 3)]
    public string Reason { get; set; } = string.Empty;
}


public sealed record AdminSpecializationDto(
    Guid Id,
    string Name,
    string Description,
    bool IsActive,
    int DoctorsCount);

public sealed class SaveSpecializationRequest
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }
}


public sealed record ClinicSettingsDto(
    string TimeZoneId,
    int DefaultSlotMinutes,
    int CancelCutoffHours,
    int ReminderLeadHours,
    int MinimumBookingLeadHours);

public sealed class UpdateClinicSettingsRequest
{
    [Required]
    [StringLength(100)]
    public string TimeZoneId { get; set; } = string.Empty;

    [Range(5, 120)]
    public int DefaultSlotMinutes { get; set; }

    [Range(0, 72)]
    public int CancelCutoffHours { get; set; }

    [Range(1, 72)]
    public int ReminderLeadHours { get; set; }

    [Range(0, 72)]
    public int MinimumBookingLeadHours { get; set; }
}


public sealed class AdminAppointmentFilter
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? DoctorProfileId { get; set; }
    public Guid? PatientProfileId { get; set; }
    public AppointmentStatus? Status { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public sealed record AdminAppointmentDto(
    Guid Id,
    DateTime StartUtc,
    DateTime EndUtc,
    string Status,
    decimal FeeSnapshot,
    DateTime CreatedAtUtc,
    Guid? PreviousAppointmentId,
    Guid DoctorProfileId,
    string DoctorName,
    string DoctorCity,
    Guid PatientProfileId,
    string PatientName,
    string? PatientPhone);