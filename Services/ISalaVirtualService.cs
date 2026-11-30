using GestorEquipos.Models.ViewModels.SalaVirtual;

namespace Gestor_Equipos.Services
{
    public interface ISalaVirtualService
    {
        Task<SalaVirtualAgendaViewModel> GetDisponibilidadAsync(
            int actingUsersId, string actingUserRole, int diasAdelante = 14, CancellationToken ct = default);

        Task<int> ReservarAsync(SalaVirtualReservarViewModel vm, int actingUsersId, CancellationToken ct = default);

        Task CancelarAsync(int reservaId, int actingUsersId, CancellationToken ct = default);
    }
}
