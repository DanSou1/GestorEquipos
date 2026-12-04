using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    public class UserSystem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Username { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string PasswordHash { get; set; } = string.Empty;

        public Guid SecurityStamp { get; set; } = Guid.NewGuid();

        // true por defecto para toda cuenta Colaborador creada automáticamente (ver
        // UserAdminService.CreateUserWithLoginAsync y AuthBootstrapper.EnsureColaboradorLoginsBackfilledAsync);
        // las cuentas Admin/Técnico/Auditor creadas manualmente por AccessAccountController quedan en false.
        public bool MustChangePassword { get; set; }

        // PIN de recuperación de contraseña (flujo público "olvidé mi contraseña" desde el
        // login, ver ForgotPasswordController/PasswordResetService). Se hashea con el mismo
        // IPasswordHasher<UserSystem> que las contraseñas; los 3 campos se limpian al usarse,
        // expirar, o agotar los intentos — null/0 significa "sin PIN activo".
        [MaxLength(500)]
        public string? PasswordResetPinHash { get; set; }

        public DateTime? PasswordResetPinExpiresAtUtc { get; set; }

        public int PasswordResetAttempts { get; set; }

        [Required]
        [ForeignKey("Rol")]
        public int RolId { get; set; }

        [Required]
        [ForeignKey("User")]
        public int UserId { get; set; }

        public Rol Rol { get; set; } = null!;
        public Users User { get; set; } = null!;
    }
}
