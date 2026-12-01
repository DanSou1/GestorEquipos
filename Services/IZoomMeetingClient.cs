namespace Gestor_Equipos.Services
{
    public record ZoomMeetingResult(long MeetingId, string JoinUrl, string? Passcode);

    // Para el calendario de Sala Virtual (GET SalaVirtual/Eventos) — a diferencia de
    // GetUpcomingMeetingsAsync (solo Start/End, usado para chequeo de solapes), esto trae
    // además el asunto y el id de Zoom, para poder mostrar y des-duplicar contra reservas
    // creadas desde la app.
    public record ZoomMeetingSummary(long MeetingId, string Topic, DateTime StartLocal, DateTime EndLocal);

    // Todas las horas que cruzan esta interfaz son hora local de Colombia (sin offset, mismo
    // criterio que CitaTI.FechaHora) — la conversión a/desde UTC que exige la API de Zoom es
    // responsabilidad exclusiva de la implementación (ver ZoomMeetingClient/ColombiaTime), para
    // que el resto de la app nunca tenga que pensar en UTC para estas fechas.
    public interface IZoomMeetingClient
    {
        Task<ZoomMeetingResult> CreateMeetingAsync(
            string accountEmail, string topic, DateTime startTimeLocal, int durationMinutes, bool recordToCloud, CancellationToken ct = default);

        Task DeleteMeetingAsync(long meetingId, CancellationToken ct = default);

        Task<bool> MeetingExistsAsync(long meetingId, CancellationToken ct = default);

        Task<List<(DateTime Start, DateTime End)>> GetUpcomingMeetingsAsync(string accountEmail, CancellationToken ct = default);

        Task<List<ZoomMeetingSummary>> GetUpcomingMeetingDetailsAsync(string accountEmail, CancellationToken ct = default);
    }
}
