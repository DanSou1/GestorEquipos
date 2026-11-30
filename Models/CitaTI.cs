using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    public enum CitaTIEstado
    {
        Programada = 0,
        // Ningún flujo actual la asigna todavía más allá de CancelAsync — forward-compatible a
        // costo cero: el índice único filtrado de abajo ya necesita distinguir "ocupa el slot"
        // de "no lo ocupa".
        Cancelada = 1
    }

    // Slot genérico de soporte TI: no se agenda con un técnico específico, cualquiera puede
    // atenderla — ver CitaTIService.ScheduleAsync. CasoTIId es 1:0..1 por caso en la práctica
    // (solo una cita "Programada" a la vez por caso, reforzado en el servicio, no en la BD).
    public class CitaTI
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey("CasoTI")]
        public int CasoTIId { get; set; }

        [Required]
        public DateTime FechaHora { get; set; }

        [Required]
        public int DurationMinutes { get; set; }

        [Required]
        public CitaTIEstado Estado { get; set; } = CitaTIEstado.Programada;

        [Required]
        public DateTime CreatedAtUtc { get; set; }

        // Auditoría de qué cuenta hizo la reserva (puede ser el propio Colaborador, o un
        // Técnico/Administrador agendando/reprogramando en su nombre).
        [Required]
        [ForeignKey("CreatedByUserSystem")]
        public int CreatedByUserSystemId { get; set; }

        public CasoTI CasoTI { get; set; } = null!;
        public UserSystem CreatedByUserSystem { get; set; } = null!;
    }
}
