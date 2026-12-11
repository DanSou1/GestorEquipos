using GestorEquipos.Models.ViewModels.CitaTI;

namespace Gestor_Equipos.Services
{
    public interface ICitaTIService
    {
        Task<CitaTIAgendarViewModel> GetAvailableSlotsAsync(
            int casoId, int actingUsersId, string actingUserRole, int diasAdelante = 14, CancellationToken ct = default);

        // Disponibilidad semanal sin depender de un caso existente — usada por el toggle opcional
        // de Create.cshtml, donde el caso aún no se guardó. No valida RequiereAgendarCita (ese
        // chequeo es exclusivo del flujo obligatorio vía GetAvailableSlotsAsync).
        Task<CitaTIWeekAvailabilityViewModel> GetWeekAvailabilityAsync(
            DateOnly weekStart, string actingUserRole, CancellationToken ct = default);

        Task<int> ScheduleAsync(
            int casoId, DateTime fechaHora, int actingUserSystemId, int actingUsersId, string actingUserRole,
            Func<int, string>? buildCaseUrl = null, CancellationToken ct = default);

        // Núcleo transaccional de ScheduleAsync (cancela la cita activa previa si la hay,
        // revalida colisión, inserta), extraído para que un caller que ya tenga abierta su propia
        // transacción Serializable (ej. CasoTIService.CreateAsync creando caso+cita atómicos)
        // pueda reutilizarlo sin anidar transacciones. No valida acceso/rol/RequiereAgendarCita —
        // eso es responsabilidad del caller.
        Task<int> ScheduleWithinTransactionAsync(int casoId, DateTime fechaHora, int actingUserSystemId, CancellationToken ct = default);

        // Correo best-effort de confirmación de cita — recarga caso+cita por id para que un
        // caller externo no necesite tener cargada la navegación Persona.
        Task NotifyCitaScheduledAsync(int casoId, Func<int, string>? buildCaseUrl, CancellationToken ct = default);

        Task CancelAsync(
            int citaId, int actingUserSystemId, int actingUsersId, string actingUserRole,
            Func<int, string>? buildCaseUrl = null, CancellationToken ct = default);

        Task<List<CitaTIAgendaItemViewModel>> GetAgendaAsync(DateOnly? desde = null, DateOnly? hasta = null, CancellationToken ct = default);
    }
}
