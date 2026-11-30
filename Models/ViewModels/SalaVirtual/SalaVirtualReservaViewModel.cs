namespace GestorEquipos.Models.ViewModels.SalaVirtual
{
    public class SalaVirtualReservaViewModel
    {
        public int Id { get; set; }
        public string Asunto { get; set; } = string.Empty;
        public DateTime FechaHoraInicio { get; set; }
        public int DurationMinutes { get; set; }
        public bool Grabar { get; set; }
        public string JoinUrl { get; set; } = string.Empty;
        public long MeetingId { get; set; }
        public string? Passcode { get; set; }
        public SalaVirtualReservaEstado Estado { get; set; }
    }
}
