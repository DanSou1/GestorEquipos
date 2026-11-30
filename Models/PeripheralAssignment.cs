using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    public class PeripheralAssignment
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey("Peripheral")]
        public int PeripheralId { get; set; }

        [Required]
        [ForeignKey("User")]
        public int UserId { get; set; }

        [Required]
        public DateOnly DateAsignation { get; set; }

        // Foto del estado físico al momento de esta entrega — una entrega real a una persona y
        // una baja a RAES son, mecánicamente, la misma operación (una fila nueva aquí vía
        // AssignAsync), así que estas columnas cubren ambos casos. Nunca se completan en las
        // auto-asignaciones silenciosas (AddAsync/UpdateAsync heredando el titular del Desktop).
        [MaxLength(100)]
        public string? FotoFileName { get; set; }
        [MaxLength(100)]
        public string? FotoContentType { get; set; }
        [MaxLength(100)]
        public string? FotoNovedadFileName { get; set; }
        [MaxLength(100)]
        public string? FotoNovedadContentType { get; set; }
        [MaxLength(300)]
        public string? NovedadDescripcion { get; set; }

        // Navigation properties
        public Peripheral Peripheral { get; set; } = null!;
        public Users User { get; set; } = null!;
    }
}
