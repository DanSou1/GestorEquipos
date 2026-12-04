using Gestor_Equipos.Data;
using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Implementations;
using GestorEquipos.Models;
using GestorEquipos.Tests.TestDoubles;
using Microsoft.AspNetCore.Identity;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class PasswordResetServiceTests
    {
        private static readonly PasswordHasher<UserSystem> Hasher = new();

        private static PasswordResetService CreateService(MyDbContext db, RecordingEmailService? emailService = null)
        {
            return new PasswordResetService(db, Hasher, emailService ?? new RecordingEmailService());
        }

        private static int SeedRole(MyDbContext db, string name = "Colaborador")
        {
            var role = new Rol { Name = name };
            db.Rols.Add(role);
            db.SaveChanges();
            return role.Id;
        }

        private static UserSystem SeedAccount(MyDbContext db, int rolId, string email, string password, bool activo = true)
        {
            var person = TestHelpers.CreateUser(db, "Daniel", activo, email);
            var userSystem = new UserSystem
            {
                UserId = person.Id,
                Username = email,
                RolId = rolId,
                PasswordHash = string.Empty
            };
            userSystem.PasswordHash = Hasher.HashPassword(userSystem, password);
            db.UserSystems.Add(userSystem);
            db.SaveChanges();
            return userSystem;
        }

        private static string BuildUrl(string email) => $"https://app.local/ForgotPassword/Reset?email={email}";

        [Fact]
        public async Task RequestPinAsync_ExistingActiveEmail_SendsEmailAndPersistsHashedPin()
        {
            using var db = TestHelpers.CreateDbContext();
            var rolId = SeedRole(db);
            var account = SeedAccount(db, rolId, "daniel@empresa.local", "OldPass123");
            var email = new RecordingEmailService();
            var service = CreateService(db, email);

            await service.RequestPinAsync("Daniel@Empresa.local", BuildUrl);

            Assert.Single(email.Sent);
            Assert.Equal("daniel@empresa.local", email.Sent[0].ToEmail);

            var reloaded = db.UserSystems.Single(us => us.Id == account.Id);
            Assert.NotNull(reloaded.PasswordResetPinHash);
            Assert.NotEqual(string.Empty, reloaded.PasswordResetPinHash);
            Assert.NotNull(reloaded.PasswordResetPinExpiresAtUtc);
            Assert.True(reloaded.PasswordResetPinExpiresAtUtc > DateTime.UtcNow.AddMinutes(10));
            Assert.Equal(0, reloaded.PasswordResetAttempts);

            // El PIN en texto plano (6 dígitos) nunca debe quedar guardado tal cual.
            Assert.DoesNotContain(reloaded.PasswordResetPinHash!, email.Sent[0].BodyHtml);
        }

        [Fact]
        public async Task RequestPinAsync_UnknownOrInactiveEmail_DoesNotSendEmailOrThrow()
        {
            using var db = TestHelpers.CreateDbContext();
            var rolId = SeedRole(db);
            SeedAccount(db, rolId, "inactivo@empresa.local", "OldPass123", activo: false);
            var email = new RecordingEmailService();
            var service = CreateService(db, email);

            await service.RequestPinAsync("no-existe@empresa.local", BuildUrl);
            await service.RequestPinAsync("inactivo@empresa.local", BuildUrl);

            Assert.Empty(email.Sent);
        }

        [Fact]
        public async Task RequestPinAsync_EmailSendFails_DoesNotPersistPin()
        {
            using var db = TestHelpers.CreateDbContext();
            var rolId = SeedRole(db);
            var account = SeedAccount(db, rolId, "daniel@empresa.local", "OldPass123");
            var email = new RecordingEmailService { ThrowOnSend = true };
            var service = CreateService(db, email);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.RequestPinAsync("daniel@empresa.local", BuildUrl));

            var reloaded = db.UserSystems.Single(us => us.Id == account.Id);
            Assert.Null(reloaded.PasswordResetPinHash);
            Assert.Null(reloaded.PasswordResetPinExpiresAtUtc);
        }

        [Fact]
        public async Task ConfirmAsync_CorrectPin_ChangesPasswordRotatesStampAndClearsPin()
        {
            using var db = TestHelpers.CreateDbContext();
            var rolId = SeedRole(db);
            var account = SeedAccount(db, rolId, "daniel@empresa.local", "OldPass123");
            var originalStamp = account.SecurityStamp;
            account.PasswordResetPinHash = Hasher.HashPassword(account, "123456");
            account.PasswordResetPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(10);
            db.SaveChanges();

            var service = CreateService(db);
            var result = await service.ConfirmAsync("daniel@empresa.local", "123456", "NewPass456");

            Assert.Equal(PasswordResetResult.Ok, result);

            var reloaded = db.UserSystems.Single(us => us.Id == account.Id);
            Assert.Equal(PasswordVerificationResult.Success, Hasher.VerifyHashedPassword(reloaded, reloaded.PasswordHash, "NewPass456"));
            Assert.NotEqual(originalStamp, reloaded.SecurityStamp);
            Assert.False(reloaded.MustChangePassword);
            Assert.Null(reloaded.PasswordResetPinHash);
            Assert.Null(reloaded.PasswordResetPinExpiresAtUtc);
            Assert.Equal(0, reloaded.PasswordResetAttempts);
        }

        [Fact]
        public async Task ConfirmAsync_WrongPin_IncrementsAttemptsAndDoesNotChangePassword()
        {
            using var db = TestHelpers.CreateDbContext();
            var rolId = SeedRole(db);
            var account = SeedAccount(db, rolId, "daniel@empresa.local", "OldPass123");
            account.PasswordResetPinHash = Hasher.HashPassword(account, "123456");
            account.PasswordResetPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(10);
            db.SaveChanges();

            var service = CreateService(db);
            var result = await service.ConfirmAsync("daniel@empresa.local", "000000", "NewPass456");

            Assert.Equal(PasswordResetResult.InvalidEmailOrPin, result);

            var reloaded = db.UserSystems.Single(us => us.Id == account.Id);
            Assert.Equal(1, reloaded.PasswordResetAttempts);
            Assert.Equal(PasswordVerificationResult.Success, Hasher.VerifyHashedPassword(reloaded, reloaded.PasswordHash, "OldPass123"));
        }

        [Fact]
        public async Task ConfirmAsync_ExpiredPin_ReturnsExpiredAndClearsPin()
        {
            using var db = TestHelpers.CreateDbContext();
            var rolId = SeedRole(db);
            var account = SeedAccount(db, rolId, "daniel@empresa.local", "OldPass123");
            account.PasswordResetPinHash = Hasher.HashPassword(account, "123456");
            account.PasswordResetPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(-1);
            db.SaveChanges();

            var service = CreateService(db);
            var result = await service.ConfirmAsync("daniel@empresa.local", "123456", "NewPass456");

            Assert.Equal(PasswordResetResult.Expired, result);

            var reloaded = db.UserSystems.Single(us => us.Id == account.Id);
            Assert.Null(reloaded.PasswordResetPinHash);
        }

        [Fact]
        public async Task ConfirmAsync_AfterMaxAttempts_InvalidatesPinEvenWithCorrectValue()
        {
            using var db = TestHelpers.CreateDbContext();
            var rolId = SeedRole(db);
            var account = SeedAccount(db, rolId, "daniel@empresa.local", "OldPass123");
            account.PasswordResetPinHash = Hasher.HashPassword(account, "123456");
            account.PasswordResetPinExpiresAtUtc = DateTime.UtcNow.AddMinutes(10);
            account.PasswordResetAttempts = 5;
            db.SaveChanges();

            var service = CreateService(db);
            var result = await service.ConfirmAsync("daniel@empresa.local", "123456", "NewPass456");

            Assert.Equal(PasswordResetResult.TooManyAttempts, result);

            var reloaded = db.UserSystems.Single(us => us.Id == account.Id);
            Assert.Null(reloaded.PasswordResetPinHash);
            Assert.Equal(PasswordVerificationResult.Success, Hasher.VerifyHashedPassword(reloaded, reloaded.PasswordHash, "OldPass123"));
        }

        [Fact]
        public async Task ConfirmAsync_UnknownEmail_ReturnsInvalidWithoutThrowing()
        {
            using var db = TestHelpers.CreateDbContext();
            var service = CreateService(db);

            var result = await service.ConfirmAsync("no-existe@empresa.local", "123456", "NewPass456");

            Assert.Equal(PasswordResetResult.InvalidEmailOrPin, result);
        }
    }
}
