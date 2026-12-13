namespace MediCare.Services.Reporting;

public sealed record StatusCountDto(string Status, int Count);

public sealed record AdminOverviewDto(
    int TotalPatients,
    int ActivePatients,
    int ApprovedDoctors,
    int PendingDoctors,
    int TotalAppointments,
    IReadOnlyList<StatusCountDto> AppointmentsByStatus,
    decimal ExpectedRevenue,
    string RevenueNote);

public sealed record MonthlyAppointmentsItemDto(
    int Month,
    int Total,
    int Pending,
    int Confirmed,
    int Rejected,
    int Cancelled,
    int Rescheduled,
    int Completed,
    int NoShow);

public sealed record MonthlyAppointmentsDto(
    int Year,
    string TimeZone,
    IReadOnlyList<MonthlyAppointmentsItemDto> Months);

public sealed record MonthlyRevenueItemDto(
    int Month,
    int CompletedAppointments,
    decimal ExpectedRevenue);

public sealed record MonthlyRevenueDto(
    int Year,
    string Label,
    decimal YearTotal,
    IReadOnlyList<MonthlyRevenueItemDto> Months);

public sealed record TopDoctorDto(
    Guid DoctorProfileId,
    string DoctorName,
    string City,
    int CompletedAppointments,
    decimal ExpectedRevenue);

public sealed record TopSpecializationDto(
    Guid SpecializationId,
    string Name,
    int CompletedAppointments);

public sealed record AgeBandDto(string Band, int Count);

public sealed record MonthlyRegistrationDto(int Year, int Month, int Count);

public sealed record PatientTrendsDto(
    IReadOnlyList<AgeBandDto> AgeBands,
    int PatientsWithoutBirthDate,
    IReadOnlyList<MonthlyRegistrationDto> Registrations);