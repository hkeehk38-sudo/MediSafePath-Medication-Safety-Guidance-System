using System.Globalization;
using MediCare.Data.Constants;
using MediCare.Services.Interfaces;

namespace MediCare.Services.NotificationDelivery;

public sealed record EmailTemplateContext(
    string RecipientName,
    string? DoctorName,
    string? PatientName,
    DateTime? StartLocal,
    bool RecipientIsDoctor);

public static class NotificationEmailTemplates
{
    public static NotificationEmailContent? Build(string type, EmailTemplateContext context)
    {
        var when = Describe(context.StartLocal);
        var doctor = string.IsNullOrWhiteSpace(context.DoctorName)
            ? "your doctor"
            : $"Dr. {context.DoctorName}";
        var patient = string.IsNullOrWhiteSpace(context.PatientName)
            ? "a patient"
            : context.PatientName!;
        var otherParty = context.RecipientIsDoctor ? patient : doctor;

        return type switch
        {
            NotificationTypes.NewAppointmentRequest => Make(
                "New appointment request",
                "New appointment request",
                $"{Capitalize(patient)} requested an appointment {when}.",
                "Please open MediCare to confirm or reject the request."),

            NotificationTypes.AppointmentConfirmed => Make(
                "Your appointment is confirmed",
                "Appointment confirmed",
                $"Your appointment with {doctor} {when} was confirmed."),

            NotificationTypes.AppointmentRejected => Make(
                "Your appointment request was declined",
                "Appointment request declined",
                $"{Capitalize(doctor)} could not accept your appointment request {when}.",
                "You can book another time from MediCare."),

            NotificationTypes.AppointmentCancelled => Make(
                "Appointment cancelled",
                "Appointment cancelled",
                $"The appointment {when} with {otherParty} was cancelled."),

            NotificationTypes.AppointmentRescheduled => Make(
                "Appointment rescheduled",
                "Appointment rescheduled",
                $"{Capitalize(patient)} moved their appointment to a new time: {when}.",
                "Please review it in MediCare."),

            NotificationTypes.AppointmentReminder24h => Make(
                "Appointment reminder",
                "Appointment reminder",
                $"Reminder: you have an appointment with {doctor} {when}."),

            NotificationTypes.DoctorApproved => Make(
                "Your MediCare account was approved",
                "Account approved",
                "Your doctor account was approved.",
                "You can now manage your schedule and receive appointment requests."),

            NotificationTypes.DoctorRejected => Make(
                "Your MediCare registration was not approved",
                "Registration not approved",
                "Your doctor registration was not approved.",
                "Please contact the clinic for details."),

            NotificationTypes.DoctorSuspended => Make(
                "Your MediCare account was suspended",
                "Account suspended",
                "Your doctor account was suspended.",
                "Please contact the clinic for details."),

            _ => null
        };
    }

    private static NotificationEmailContent Make(
        string subject,
        string heading,
        params string[] lines)
    {
        return new NotificationEmailContent(subject, heading, lines);
    }

    private static string Describe(DateTime? startLocal)
    {
        if (startLocal is null)
        {
            return "at the scheduled time";
        }

        var date = startLocal.Value.ToString("dddd, d MMMM yyyy", CultureInfo.InvariantCulture);
        var time = startLocal.Value.ToString("h:mm tt", CultureInfo.InvariantCulture);

        return $"on {date} at {time}";
    }

    private static string Capitalize(string value)
    {
        return string.IsNullOrEmpty(value)
            ? value
            : char.ToUpperInvariant(value[0]) + value[1..];
    }
}