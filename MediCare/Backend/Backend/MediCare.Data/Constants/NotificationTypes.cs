namespace MediCare.Data.Constants;

public static class NotificationTypes
{
    public const string NewAppointmentRequest = "NewAppointmentRequest";
    public const string AppointmentConfirmed = "AppointmentConfirmed";
    public const string AppointmentRejected = "AppointmentRejected";
    public const string AppointmentCancelled = "AppointmentCancelled";
    public const string AppointmentRescheduled = "AppointmentRescheduled";
    public const string AppointmentCompleted = "AppointmentCompleted";
    public const string AppointmentNoShow = "AppointmentNoShow";
    public const string AppointmentReminder24h = "AppointmentReminder24h";
    public const string DoctorApproved = "DoctorApproved";
    public const string DoctorRejected = "DoctorRejected";
    public const string DoctorSuspended = "DoctorSuspended";

    public static readonly IReadOnlySet<string> EmailTypes = new HashSet<string>
    {
        NewAppointmentRequest,
        AppointmentConfirmed,
        AppointmentRejected,
        AppointmentCancelled,
        AppointmentRescheduled,
        DoctorApproved,
        DoctorRejected,
        DoctorSuspended
    };
}