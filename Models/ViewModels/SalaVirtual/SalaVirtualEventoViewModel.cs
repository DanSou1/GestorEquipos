namespace GestorEquipos.Models.ViewModels.SalaVirtual
{
    // Un evento del calendario (GET SalaVirtual/Eventos) — mezcla reservas locales (Programada,
    // con el nombre real de quien la creó) con reuniones creadas directo en Zoom fuera del
    // aplicativo (sin identidad local, se etiquetan con la cuenta Zoom usada). El controller
    // traduce esto al formato de evento que espera FullCalendar (title/start/end/extendedProps).
    public class SalaVirtualEventoViewModel
    {
        public string Asunto { get; set; } = string.Empty;
        public DateTime Inicio { get; set; }
        public DateTime Fin { get; set; }
        public string Creador { get; set; } = string.Empty;
    }
}
