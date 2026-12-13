using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MediCare.API.Options;
using MediCare.Services.Interfaces;
using Microsoft.Extensions.Options;
using MimeKit;
using System.Text.Encodings.Web;

namespace MediCare.API.Services;

public sealed class SmtpNotificationEmailSender : INotificationEmailSender
{
    private readonly SmtpOptions _smtpOptions;
    private readonly FrontendOptions _frontendOptions;

    public SmtpNotificationEmailSender(
        IOptions<SmtpOptions> smtpOptions,
        IOptions<FrontendOptions> frontendOptions)
    {
        _smtpOptions = smtpOptions.Value;
        _frontendOptions = frontendOptions.Value;
    }

    public async Task SendAsync(
        string recipientEmail,
        string recipientName,
        NotificationEmailContent content,
        CancellationToken cancellationToken = default)
    {
        var appUrl = TryGetAppUrl();

        var textBody =
            $"Hello {recipientName},\n\n" +
            string.Join("\n\n", content.Lines) +
            (appUrl is null ? string.Empty : $"\n\nOpen MediCare: {appUrl}") +
            "\n\nThis is an automated message from MediCare.";

        var htmlBody = BuildHtml(recipientName, content, appUrl);

        var message = new MimeMessage();

        message.From.Add(new MailboxAddress(_smtpOptions.FromName, _smtpOptions.FromEmail));
        message.To.Add(MailboxAddress.Parse(recipientEmail));   
        message.Subject = content.Subject;
        message.Body = new BodyBuilder
        {
            TextBody = textBody,
            HtmlBody = htmlBody
        }.ToMessageBody();

        using var smtpClient = new SmtpClient();

        await smtpClient.ConnectAsync(
            _smtpOptions.Host,
            _smtpOptions.Port,
            SecureSocketOptions.StartTls,
            cancellationToken);

        await smtpClient.AuthenticateAsync(
            _smtpOptions.Username,
            _smtpOptions.Password,
            cancellationToken);

        await smtpClient.SendAsync(message, cancellationToken);
        await smtpClient.DisconnectAsync(quit: true, cancellationToken);
    }

    private string? TryGetAppUrl()
    {
        return Uri.TryCreate(_frontendOptions.BaseUrl, UriKind.Absolute, out var uri)
            ? uri.ToString()
            : null;
    }

    private static string BuildHtml(
        string recipientName,
        NotificationEmailContent content,
        string? appUrl)
    {
        var encoder = HtmlEncoder.Default;

        var linesHtml = string.Join(
            string.Empty,
            content.Lines.Select(line => $"<p>{encoder.Encode(line)}</p>"));

        var buttonHtml = appUrl is null
            ? string.Empty
            : $"""
               <p>
                   <a href="{encoder.Encode(appUrl)}"
                      style="display:inline-block;padding:12px 20px;background:#438fe0;color:#ffffff;text-decoration:none;border-radius:6px">
                       Open MediCare
                   </a>
               </p>
               """;

        return $"""
            <!doctype html>
            <html lang="en">
            <body style="font-family:Arial,sans-serif;color:#20324a">
                <h2>{encoder.Encode(content.Heading)}</h2>
                <p>Hello {encoder.Encode(recipientName)},</p>
                {linesHtml}
                {buttonHtml}
                <p style="color:#6b7a90;font-size:12px">
                    This is an automated message from MediCare. You can change your
                    notification preferences in your account settings.
                </p>
            </body>
            </html>
            """;
    }
}