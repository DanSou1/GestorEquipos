namespace Gestor_Equipos.Services
{
    public enum PasswordResetResult
    {
        Ok,
        InvalidEmailOrPin,
        Expired,
        TooManyAttempts
    }

    public interface IPasswordResetService
    {
        Task RequestPinAsync(string email, Func<string, string> buildResetUrl, CancellationToken cancellationToken = default);

        Task<PasswordResetResult> ConfirmAsync(string email, string pin, string newPassword, CancellationToken cancellationToken = default);
    }
}
