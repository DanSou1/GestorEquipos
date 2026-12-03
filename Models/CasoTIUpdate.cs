using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    // Historial append-only de actualizaciones de seguimiento de un CasoTI (avances,
    // justificaciones de demora) — lo postea el técnico asignado/Administrador o el Colaborador
    // dueño del caso, ver CasoTIService.AddUpdateAsync. Nunca se edita ni se borra una fila ya
    // creada, mismo criterio que CargoAssignment/Asignation.
    public class CasoTIUpdate
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey("CasoTI")]
        public int CasoTIId { get; set; }

        // Cuenta que posteó la actualización (técnico, Administrador o el Colaborador dueño).
        [Required]
        [ForeignKey("AuthorUserSystem")]
        public int AuthorUserSystemId { get; set; }

        [Required]
        [MaxLength(2000)]
        public string Mensaje { get; set; } = string.Empty;

        [Required]
        public DateTime CreatedAtUtc { get; set; }

        public CasoTI CasoTI { get; set; } = null!;
        public UserSystem AuthorUserSystem { get; set; } = null!;
    }
}
