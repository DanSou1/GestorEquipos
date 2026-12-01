namespace GestorEquipos.Models.ViewModels.SalaVirtual
{
    // El calendario de "quién está ocupado cuándo" vive aparte (ver SalaVirtualEventoViewModel,
    // servido por SalaVirtualController.Eventos) — este ViewModel es solo "mis reservas + permisos".
    public class SalaVirtualAgendaViewModel
    {
        // Vacío para Auditor (solo lectura, sin reservas propias).
        public List<SalaVirtualReservaViewModel> MisReservas { get; set; } = new();

        public bool PuedeReservar { get; set; }
    }
}
