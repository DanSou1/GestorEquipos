namespace GestorEquipos.Models.ViewModels.CitaTI
{
    // Resumen embebido en CasoTIDetailViewModel.CitaActiva para que Details.cshtml pueda
    // mostrar "Cancelar"/"Reprogramar" en vez de "Agendar" cuando ya hay una cita activa.
    public class CitaTIResumenViewModel
    {
        public int Id { get; set; }
        public DateTime FechaHora { get; set; }
    }
}
