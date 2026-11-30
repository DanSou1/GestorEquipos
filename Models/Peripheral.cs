using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    public class Peripheral
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey("Desktop")]
        public int? DesktopId { get; set; }

        [Required]
        [ForeignKey("PeripheralType")]
        public int PeripheralTypeId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Brand { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Model { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Serial { get; set; }

        [Required]
        public bool Estado { get; set; } = true;

        // Foto del estado físico al registrar el periférico en el inventario — siempre
        // opcional, nunca bloquea AddAsync. Mismo criterio que Desktop.FotoFileName.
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

        public Desktop? Desktop { get; set; }
        public PeripheralType PeripheralType { get; set; } = null!;
        public ICollection<PeripheralAssignment> Assignments { get; set; } = new List<PeripheralAssignment>();
        public ICollection<PeripheralMaintenance> Maintenances { get; set; } = new List<PeripheralMaintenance>();
    }
}
