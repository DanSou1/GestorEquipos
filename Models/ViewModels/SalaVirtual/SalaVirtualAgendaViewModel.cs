namespace GestorEquipos.Models.ViewModels.SalaVirtual
{
    public class SalaVirtualAgendaViewModel
    {
        public List<SalaVirtualOcupacionViewModel> Ocupados { get; set; } = new();

        // Vacío para Auditor (solo lectura, sin reservas propias).
        public List<SalaVirtualReservaViewModel> MisReservas { get; set; } = new();

        public bool PuedeReservar { get; set; }
    }
}
