using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models;

namespace Gestor_Equipos.Services
{
    // Única fuente de verdad de "¿puede este actor ver/actuar sobre este CasoTI?" — extraída de
    // CasoTIService.GetDetailAsync para que la reutilicen también el endpoint de foto y el
    // módulo de citas, sin duplicar la regla.
    public static class CasoTIAccessRules
    {
        public static bool CanAccessCaso(CasoTI caso, int actingUsersId, string actingUserRole)
        {
            if (actingUserRole == AuthBootstrapper.ColaboradorRoleName && caso.PersonaUserId != actingUsersId)
            {
                return false;
            }

            if (actingUserRole == AuthBootstrapper.AuditorRoleName && caso.Estado != CasoTIEstado.Resuelto)
            {
                return false;
            }

            return true;
        }
    }
}
