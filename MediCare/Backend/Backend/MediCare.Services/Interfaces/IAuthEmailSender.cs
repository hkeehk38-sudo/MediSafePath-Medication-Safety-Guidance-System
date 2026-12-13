namespace MediCare.Services.Interfaces;

public interface IAuthEmailSender
{
    Task SendConfirmationAsync(
        string email,
        string fullName,
        string token,
        CancellationToken cancellationToken = default);

    Task SendPasswordResetAsync(
        string email,
        string fullName,
        string token,
        CancellationToken cancellationToken = default);
}