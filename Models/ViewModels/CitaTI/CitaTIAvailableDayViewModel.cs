namespace GestorEquipos.Models.ViewModels.CitaTI
{
    public class CitaTIAvailableDayViewModel
    {
        public DateOnly Dia { get; set; }
        public List<CitaTISlotViewModel> Slots { get; set; } = new();
    }
}
