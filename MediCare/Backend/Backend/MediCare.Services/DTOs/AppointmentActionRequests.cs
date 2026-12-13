using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel.DataAnnotations;

namespace MediCare.Services.DTOs;

public sealed class RejectAppointmentRequest
{
    [Required]
    [StringLength(300, MinimumLength = 1)]
    public string Reason { get; init; } = string.Empty;
}

public sealed class CancelAppointmentRequest
{
    [StringLength(300)]
    public string? Reason { get; init; }
}