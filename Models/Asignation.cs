using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace GestorEquipos.Models
{
    public class Asignation
    {
        [Key]
        public int Id { get; set; }
        [Required]
        [ForeignKey("Desktop")]
        public int DesktopId { get; set; }
        [Required]
        [ForeignKey("User")]
        public int UserId { get; set; }
        [Required]
        public DateOnly DateAsignation { get; set; }

        // Foto del estado físico al momento de esta entrega — una entrega real a una persona y
        // una baja a RAES son, mecánicamente, la misma operación (una fila nueva aquí vía
        // AssignAsync), así que estas columnas cubren ambos casos. Nunca se completan al
        // devolver/liberar (ReturnAsync nunca las pasa) ni en las auto-asignaciones silenciosas.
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
        public Desktop Desktop { get; set; }
        public Users User { get; set; }
    }
}
