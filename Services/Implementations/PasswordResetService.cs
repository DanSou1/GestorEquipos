using System.Security.Cryptography;
using Gestor_Equipos.Data;
using GestorEquipos.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Gestor_Equipos.Services.Implementations
{
    public class PasswordResetService : IPasswordResetService
    {
        private const int PinExpirationMinutes = 15;
        private const int MaxAttempts = 5;

        private readonly MyDbContext _dbContext;
        private readonly IPasswordHasher<UserSystem> _passwordHasher;
        private readonly IEmailService _emailService;

        public PasswordResetService(MyDbContext dbContext, IPasswordHasher<UserSystem> passwordHasher, IEmailService emailService)
        {
            _dbContext = dbContext;
            _passwordHasher = passwordHasher;
            _emailService = emailService;
        }

        public async Task RequestPinAsync(string email, Func<string, string> buildResetUrl, CancellationToken cancellationToken = default)
        {
            var normalizedEmail = email.Trim().ToLowerInvariant();

            var userSystem = await _dbContext.UserSystems
                .Include(us => us.User)
                .SingleOrDefaultAsync(us => us.User.Email.ToLower() == normalizedEmail, cancellationToken);

            // Cuenta inexistente o inactiva: no se envía correo ni se lanza excepción, mismo
            // criterio anti-enumeración que LoginController (no revela si el correo existe).
            if (userSystem is null || !userSystem.User.Activo)
            {
                return;
            }

            var pin = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            var personaNombre = $"{userSystem.User.Name} {userSystem.User.LastName}";
            var body = BuildPinEmailBody(personaNombre, pin, buildResetUrl(normalizedEmail));

            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);

                // El correo se envía antes de persistir el PIN: si falla, no queda un PIN
                // guardado que la persona nunca recibió (mismo criterio que
                // CasoTIService.ResolveAsync/MaintenanceCampaignService.CompleteAndSendAsync).
                await _emailService.SendAsync(
                    userSystem.User.Email,
                    personaNombre,
                    "Recuperación de contraseña - AssetOps",
                    body,
                    Array.Empty<EmailAttachment>(),
                    cancellationToken);

                userSystem.PasswordResetPinHash = _passwordHasher.HashPassword(userSystem, pin);
                userSystem.PasswordResetPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(PinExpirationMinutes);
                userSystem.PasswordResetAttempts = 0;
                await _dbContext.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            });
        }

        public async Task<PasswordResetResult> ConfirmAsync(string email, string pin, string newPassword, CancellationToken cancellationToken = default)
        {
            var normalizedEmail = email.Trim().ToLowerInvariant();

            var userSystem = await _dbContext.UserSystems
                .Include(us => us.User)
                .SingleOrDefaultAsync(us => us.User.Email.ToLower() == normalizedEmail, cancellationToken);

            if (userSystem is null || userSystem.PasswordResetPinHash is null)
            {
                return PasswordResetResult.InvalidEmailOrPin;
            }

            if (userSystem.PasswordResetPinExpiresAtUtc is null || userSystem.PasswordResetPinExpiresAtUtc < DateTime.UtcNow)
            {
                ClearPin(userSystem);
                await _dbContext.SaveChangesAsync(cancellationToken);
                return PasswordResetResult.Expired;
            }

            if (userSystem.PasswordResetAttempts >= MaxAttempts)
            {
                ClearPin(userSystem);
                await _dbContext.SaveChangesAsync(cancellationToken);
                return PasswordResetResult.TooManyAttempts;
            }

            var verificationResult = _passwordHasher.VerifyHashedPassword(userSystem, userSystem.PasswordResetPinHash, pin);
            if (verificationResult == PasswordVerificationResult.Failed)
            {
                userSystem.PasswordResetAttempts++;
                await _dbContext.SaveChangesAsync(cancellationToken);
                return PasswordResetResult.InvalidEmailOrPin;
            }

            userSystem.PasswordHash = _passwordHasher.HashPassword(userSystem, newPassword);
            userSystem.MustChangePassword = false;
            userSystem.SecurityStamp = Guid.NewGuid();
            ClearPin(userSystem);
            await _dbContext.SaveChangesAsync(cancellationToken);
            return PasswordResetResult.Ok;
        }

        private static void ClearPin(UserSystem userSystem)
        {
            userSystem.PasswordResetPinHash = null;
            userSystem.PasswordResetPinExpiresAtUtc = null;
            userSystem.PasswordResetAttempts = 0;
        }

        private static string BuildPinEmailBody(string userName, string pin, string resetUrl) => $"""
            <p>Hola {userName},</p>
            <p>Recibimos una solicitud para restablecer tu contraseña en AssetOps.</p>
            <p>Tu PIN de verificación es: <strong>{pin}</strong> (válido por {PinExpirationMinutes} minutos).</p>
            <p>Ingresa a <a href="{resetUrl}">este enlace</a> para ingresar el PIN y tu nueva contraseña.</p>
            <p>Si no solicitaste este cambio, puedes ignorar este correo.</p>
            """;
    }
}
