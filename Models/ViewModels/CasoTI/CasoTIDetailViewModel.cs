using GestorEquipos.Models.ViewModels.CitaTI;

namespace GestorEquipos.Models.ViewModels.CasoTI
{
    public class CasoTIDetailViewModel
    {
        public int Id { get; set; }
        public DateOnly Fecha { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string Asunto { get; set; } = string.Empty;
        public int? TecnicoUserSystemId { get; set; }
        public string TecnicoNombre { get; set; } = string.Empty;
        public string PersonaNombre { get; set; } = string.Empty;
        public string? AreaSnapshot { get; set; }
        public string TipoCasoNombre { get; set; } = string.Empty;
        public string? Notas { get; set; }
        public CasoTIEstado Estado { get; set; }
        public DateTime? ResolvedAtUtc { get; set; }

        // Calculado por el servicio según el rol de quien consulta — cualquier Admin/Técnico
        // puede resolver cualquier caso Abierto o EnProgreso (ver CasoTIService.GetDetailAsync).
        public bool CanResolve { get; set; }

        // Solo el Colaborador dueño del caso, y solo mientras esté Abierto.
        public bool CanDelete { get; set; }

        // Cualquier Admin/Técnico, solo mientras el caso siga Abierto (sin técnico asignado aún).
        public bool CanTake { get; set; }

        // Admin/Técnico, o el Colaborador dueño del caso, mientras no esté Resuelto.
        public bool CanAddUpdate { get; set; }

        public List<CasoTIUpdateViewModel> Updates { get; set; } = new();

        public bool TieneFoto { get; set; }

        public bool RequiereAgendarCita { get; set; }
        public CitaTIResumenViewModel? CitaActiva { get; set; }
    }
}
