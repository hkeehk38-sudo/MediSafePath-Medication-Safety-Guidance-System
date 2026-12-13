namespace MediCare.Services.DTOs;

public sealed record DoctorScheduleDto(
    short SlotMinutes,
    IReadOnlyList<DoctorAvailabilityRequest> Availability);

public sealed record DoctorTimeOffDto(
    Guid Id,
    DateTime StartUtc,
    DateTime EndUtc,
    string? Reason);