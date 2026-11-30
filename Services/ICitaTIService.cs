using GestorEquipos.Models.ViewModels.CitaTI;

namespace Gestor_Equipos.Services
{
    public interface ICitaTIService
    {
        Task<CitaTIAgendarViewModel> GetAvailableSlotsAsync(
            int casoId, int actingUsersId, string actingUserRole, int diasAdelante = 14, CancellationToken ct = default);

        Task<int> ScheduleAsync(
            int casoId, DateTime fechaHora, int actingUserSystemId, int actingUsersId, string actingUserRole,
            Func<int, string>? buildCaseUrl = null, CancellationToken ct = default);

        Task CancelAsync(
            int citaId, int actingUserSystemId, int actingUsersId, string actingUserRole,
            Func<int, string>? buildCaseUrl = null, CancellationToken ct = default);

        Task<List<CitaTIAgendaItemViewModel>> GetAgendaAsync(DateOnly? desde = null, DateOnly? hasta = null, CancellationToken ct = default);
    }
}
