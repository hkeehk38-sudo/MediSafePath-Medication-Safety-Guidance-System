using System.ComponentModel.DataAnnotations;

namespace MediCare.Services.DTOs;

public sealed class StaffCancelAppointmentRequest
{
    [Required]
    [StringLength(300, MinimumLength = 3)]
    public string Reason { get; init; } = string.Empty;
}
