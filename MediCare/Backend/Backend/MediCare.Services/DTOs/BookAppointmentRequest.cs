using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MediCare.Services.DTOs
{
    public sealed record BookAppointmentRequest(
    Guid DoctorProfileId,
    DateTime StartUtc,
    [StringLength(500)]
    string? Reason);
}
