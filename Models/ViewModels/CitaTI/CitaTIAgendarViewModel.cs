namespace GestorEquipos.Models.ViewModels.CitaTI
{
    public class CitaTIAgendarViewModel
    {
        public int CasoId { get; set; }
        public List<CitaTIAvailableDayViewModel> Dias { get; set; } = new();
    }
}
