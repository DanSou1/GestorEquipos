namespace GestorEquipos.Models.ViewModels.CitaTI
{
    public class CitaTIAgendaItemViewModel
    {
        public int Id { get; set; }
        public DateTime FechaHora { get; set; }
        public int DurationMinutes { get; set; }
        public int CasoId { get; set; }
        public string Asunto { get; set; } = string.Empty;
        public string PersonaNombre { get; set; } = string.Empty;
        public string TipoCasoNombre { get; set; } = string.Empty;
    }
}
