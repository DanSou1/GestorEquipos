using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class CasoTIAccessRulesTests
    {
        private static CasoTI NewCaso(int personaUserId, CasoTIEstado estado = CasoTIEstado.Abierto) => new()
        {
            PersonaUserId = personaUserId,
            Estado = estado,
            Fecha = DateOnly.FromDateTime(DateTime.Now),
            CreatedAtUtc = DateTime.UtcNow
        };

        [Fact]
        public void CanAccessCaso_ColaboradorOwnCaso_ReturnsTrue()
        {
            var caso = NewCaso(personaUserId: 5);
            Assert.True(CasoTIAccessRules.CanAccessCaso(caso, actingUsersId: 5, AuthBootstrapper.ColaboradorRoleName));
        }

        [Fact]
        public void CanAccessCaso_ColaboradorOtherCaso_ReturnsFalse()
        {
            var caso = NewCaso(personaUserId: 5);
            Assert.False(CasoTIAccessRules.CanAccessCaso(caso, actingUsersId: 6, AuthBootstrapper.ColaboradorRoleName));
        }

        [Fact]
        public void CanAccessCaso_AuditorResueltoCaso_ReturnsTrue()
        {
            var caso = NewCaso(personaUserId: 5, CasoTIEstado.Resuelto);
            Assert.True(CasoTIAccessRules.CanAccessCaso(caso, actingUsersId: 99, AuthBootstrapper.AuditorRoleName));
        }

        [Fact]
        public void CanAccessCaso_AuditorAbiertoCaso_ReturnsFalse()
        {
            var caso = NewCaso(personaUserId: 5, CasoTIEstado.Abierto);
            Assert.False(CasoTIAccessRules.CanAccessCaso(caso, actingUsersId: 99, AuthBootstrapper.AuditorRoleName));
        }

        [Fact]
        public void CanAccessCaso_TecnicoOrAdministrador_AnyCaso_ReturnsTrue()
        {
            var caso = NewCaso(personaUserId: 5);
            Assert.True(CasoTIAccessRules.CanAccessCaso(caso, actingUsersId: 99, AuthBootstrapper.TecnicoSistemasRoleName));
            Assert.True(CasoTIAccessRules.CanAccessCaso(caso, actingUsersId: 99, AuthBootstrapper.AdministradorRoleName));
        }
    }
}
