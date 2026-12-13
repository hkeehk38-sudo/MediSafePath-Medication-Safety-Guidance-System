namespace MediCare.Services.Interfaces;

public sealed record NotificationEmailContent(
    string Subject,
    string Heading,
    IReadOnlyList<string> Lines);

public interface INotificationEmailSender
{
    Task SendAsync(
        string recipientEmail,
        string recipientName,
        NotificationEmailContent content,
        CancellationToken cancellationToken = default);
}