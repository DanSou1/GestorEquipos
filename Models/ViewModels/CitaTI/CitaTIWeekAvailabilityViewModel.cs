namespace GestorEquipos.Models.ViewModels.CitaTI
{
    // Disponibilidad semanal de citas SIN depender de un caso existente — usado por el toggle
    // opcional en CasoTI/Create.cshtml, donde el caso todavía no se ha guardado. A diferencia de
    // CitaTIAgendarViewModel (atado a un CasoId), siempre expone los 5 días lunes-viernes, incluso
    // sin slots, para que el cliente pueda renderizar una grilla fija de columnas.
    public class CitaTIWeekAvailabilityViewModel
    {
        public DateOnly WeekStart { get; set; }
        public DateOnly WeekEnd { get; set; }
        public List<CitaTIAvailableDayViewModel> Dias { get; set; } = new();
        public string PrevWeekStart { get; set; } = string.Empty;
        public string NextWeekStart { get; set; } = string.Empty;
        public bool CanGoToPrevWeek { get; set; }
    }
}
