using System.Globalization;
using System.Security.Claims;
using Gestor_Equipos.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace Gestor_Equipos.Services.Auth
{
    public sealed class SessionCookieEvents : CookieAuthenticationEvents
    {
        public const string SecurityStampClaimType = "SecurityStamp";
        private readonly MyDbContext _dbContext;
        private readonly ILogger<SessionCookieEvents> _logger;

        public SessionCookieEvents(MyDbContext dbContext, ILogger<SessionCookieEvents> logger)
        {
            _dbContext = dbContext;
            _logger = logger;
        }

        public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
        {
            var accountClaim = GetSingleClaim(context.Principal, ClaimTypes.NameIdentifier);
            var personClaim = GetSingleClaim(context.Principal, "UserId");
            var roleClaim = GetSingleClaim(context.Principal, ClaimTypes.Role);
            var stampClaim = GetSingleClaim(context.Principal, SecurityStampClaimType);

            if (!int.TryParse(accountClaim, NumberStyles.None, CultureInfo.InvariantCulture, out var accountId) || accountId <= 0
                || !int.TryParse(personClaim, NumberStyles.None, CultureInfo.InvariantCulture, out var personId) || personId <= 0
                || string.IsNullOrWhiteSpace(roleClaim)
                || !Guid.TryParseExact(stampClaim, "D", out var stamp) || stamp == Guid.Empty)
            {
                await RejectAsync(context, $"claims ausentes o invalidos (accountClaim='{accountClaim}', personClaim='{personClaim}', roleClaim='{roleClaim}', stampClaim='{stampClaim}')");
                return;
            }

            var account = await _dbContext.UserSystems.AsNoTracking()
                .Where(candidate => candidate.Id == accountId)
                .Select(candidate => new
                {
                    candidate.UserId,
                    candidate.SecurityStamp,
                    candidate.User.Activo,
                    RoleName = candidate.Rol.Name
                })
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

            if (account is null)
            {
                await RejectAsync(context, $"UserSystemId={accountId} ya no existe en BD");
            }
            else if (!account.Activo)
            {
                await RejectAsync(context, $"UserSystemId={accountId} cuenta inactiva");
            }
            else if (account.UserId != personId)
            {
                await RejectAsync(context, $"UserSystemId={accountId} UserId del claim ({personId}) no coincide con BD ({account.UserId})");
            }
            else if (account.SecurityStamp != stamp)
            {
                await RejectAsync(context, $"UserSystemId={accountId} SecurityStamp del claim no coincide con BD (rotado por cambio de contrasena/reactivacion)");
            }
            else if (!string.Equals(account.RoleName, roleClaim, StringComparison.Ordinal))
            {
                await RejectAsync(context, $"UserSystemId={accountId} rol del claim ('{roleClaim}') no coincide con BD ('{account.RoleName}')");
            }
        }

        private static string? GetSingleClaim(ClaimsPrincipal? principal, string type)
        {
            var claims = principal?.FindAll(type).Take(2).ToArray();
            return claims?.Length == 1 ? claims[0].Value : null;
        }

        private async Task RejectAsync(CookieValidatePrincipalContext context, string reason)
        {
            _logger.LogWarning("[SessionCookieEvents] Sesion rechazada en {Path}: {Reason}", context.HttpContext.Request.Path, reason);
            context.RejectPrincipal();
            context.ShouldRenew = false;
            await context.HttpContext.SignOutAsync(context.Scheme.Name);
        }
    }
}
