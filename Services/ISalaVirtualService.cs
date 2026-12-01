using GestorEquipos.Models.ViewModels.SalaVirtual;

namespace Gestor_Equipos.Services
{
    public interface ISalaVirtualService
    {
        Task<SalaVirtualAgendaViewModel> GetDisponibilidadAsync(
            int actingUsersId, string actingUserRole, CancellationToken ct = default);

        Task<int> ReservarAsync(SalaVirtualReservarViewModel vm, int actingUsersId, CancellationToken ct = default);

        Task CancelarAsync(int reservaId, int actingUsersId, CancellationToken ct = default);

        Task<List<SalaVirtualEventoViewModel>> GetEventosAsync(DateTime desdeLocal, DateTime hastaLocal, CancellationToken ct = default);
    }
}
