namespace MediCare.API.Options;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    private string _password = string.Empty;
    private string _fromEmail = string.Empty;

    public string Host { get; set; } = "smtp.gmail.com";

    public int Port { get; set; } = 587;

    public string Username { get; set; } = string.Empty;

    // Google shows the app password as 4 groups separated by spaces.
    // Spaces are removed so it works whether or not they were copied.
    public string Password
    {
        get => _password;
        set => _password = (value ?? string.Empty).Replace(" ", string.Empty).Trim();
    }

    // Gmail only sends from the authenticated account, so when no sender
    // address is configured the username is used.
    public string FromEmail
    {
        get => string.IsNullOrWhiteSpace(_fromEmail) ? Username : _fromEmail;
        set => _fromEmail = value ?? string.Empty;
    }

    public string FromName { get; set; } = "MediCare";
}
