using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MediCare.API.Options;
using MediCare.Services.Interfaces;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using MimeKit;
using System.Text;
using System.Text.Encodings.Web;

namespace MediCare.API.Services;

public sealed class SmtpAuthEmailSender : IAuthEmailSender
{
    private readonly SmtpOptions _smtpOptions;
    private readonly FrontendOptions _frontendOptions;

    public SmtpAuthEmailSender(
        IOptions<SmtpOptions> smtpOptions,
        IOptions<FrontendOptions> frontendOptions)
    {
        _smtpOptions = smtpOptions.Value;
        _frontendOptions = frontendOptions.Value;
    }

    public Task SendConfirmationAsync(
        string email,
        string fullName,
        string token,
        CancellationToken cancellationToken = default)
    {
        var confirmationUrl = BuildActionUrl(
            "/confirm-email.html",
            email,
            token);

        var subject = "Confirm your MediCare email address";
        var textBody =
            $"Hello {fullName},\n\n" +
            "Please confirm your email address using this link:\n" +
            $"{confirmationUrl}\n\n" +
            "If you did not create this account, you can ignore this message.";

        var htmlBody = BuildHtmlBody(
            fullName,
            "Confirm your email address",
            "Use the button below to confirm your MediCare account.",
            "Confirm email",
            confirmationUrl);

        return SendAsync(
            email,
            subject,
            textBody,
            htmlBody,
            cancellationToken);
    }

    public Task SendPasswordResetAsync(
        string email,
        string fullName,
        string token,
        CancellationToken cancellationToken = default)
    {
        var resetUrl = BuildActionUrl(
            "/reset-password.html",
            email,
            token);

        var subject = "Reset your MediCare password";
        var textBody =
            $"Hello {fullName},\n\n" +
            "Use this link to reset your MediCare password:\n" +
            $"{resetUrl}\n\n" +
            "If you did not request a password reset, you can ignore this message.";

        var htmlBody = BuildHtmlBody(
            fullName,
            "Reset your password",
            "A password reset was requested for your MediCare account.",
            "Reset password",
            resetUrl);

        return SendAsync(
            email,
            subject,
            textBody,
            htmlBody,
            cancellationToken);
    }

    private string BuildActionUrl(
        string path,
        string email,
        string token)
    {
        if (!Uri.TryCreate(
                _frontendOptions.BaseUrl,
                UriKind.Absolute,
                out var baseUri))
        {
            throw new InvalidOperationException(
                "Frontend:BaseUrl must be a valid absolute URL.");
        }

        var endpoint = new Uri(
            baseUri,
            path.TrimStart('/'));

        // The token is encoded so it can safely travel in a URL.
        var encodedToken = WebEncoders.Base64UrlEncode(
            Encoding.UTF8.GetBytes(token));

        return QueryHelpers.AddQueryString(
            endpoint.ToString(),
            new Dictionary<string, string?>
            {
                ["email"] = email,
                ["token"] = encodedToken
            });
    }

    private static string BuildHtmlBody(
        string fullName,
        string heading,
        string message,
        string buttonText,
        string actionUrl)
    {
        var safeName = HtmlEncoder.Default.Encode(fullName);
        var safeHeading = HtmlEncoder.Default.Encode(heading);
        var safeMessage = HtmlEncoder.Default.Encode(message);
        var safeButtonText = HtmlEncoder.Default.Encode(buttonText);
        var safeUrl = HtmlEncoder.Default.Encode(actionUrl);

        return $"""
            <!doctype html>
            <html lang="en">
            <body style="font-family:Arial,sans-serif;color:#20324a">
                <h2>{safeHeading}</h2>
                <p>Hello {safeName},</p>
                <p>{safeMessage}</p>
                <p>
                    <a href="{safeUrl}"
                       style="display:inline-block;padding:12px 20px;
                              background:#438fe0;color:#ffffff;
                              text-decoration:none;border-radius:6px">
                        {safeButtonText}
                    </a>
                </p>
                <p>If the button does not work, copy this link into your browser:</p>
                <p>{safeUrl}</p>
                <p>If you did not request this, you can ignore this email.</p>
                <p>MediCare</p>
            </body>
            </html>
            """;
    }

    private async Task SendAsync(
        string recipientEmail,
        string subject,
        string textBody,
        string htmlBody,
        CancellationToken cancellationToken)
    {
        var message = new MimeMessage();

        message.From.Add(
            new MailboxAddress(
                _smtpOptions.FromName,
                _smtpOptions.FromEmail));

        message.To.Add(
            MailboxAddress.Parse(recipientEmail));

        message.Subject = subject;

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

        await smtpClient.SendAsync(
            message,
            cancellationToken);

        await smtpClient.DisconnectAsync(
            quit: true,
            cancellationToken);
    }
}