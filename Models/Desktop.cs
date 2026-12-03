using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    public enum RamType
    {
        DDR2,
        DDR3,
        DDR4,
        DDR5
    }

    public class Desktop
    {
        [Key]
        public int Id { get; set; }
        [Required]
        [MaxLength(50)]
        public string NameDesktop { get; set; }
        [MaxLength(50)]
        [Required]
        public string SerialNumber { get; set; }
        [Required]
        [MaxLength(200)]
        public string Processor { get; set; }
        [Required]
        [MaxLength(100)]
        public string Disk { get; set; }
        [Required]
        [ForeignKey("DesktopType")]
        public int DesktopTypeId { get; set; }
        [Required]
        [ForeignKey("OSVersion")]
        public int OSVersionId { get; set; }
        [Required]
        [ForeignKey("Ram")]
        public int RamId { get; set; }
        [Required]
        public RamType RamType { get; set; }
        [ForeignKey("Remote")]
        public int? RemoteId { get; set; }
        [Required]
        public bool Estado { get; set; } = true;

        // Foto del estado físico al registrar el equipo en el inventario — siempre opcional,
        // nunca bloquea CreateAsync. Los bytes viven en disco (IFileStorageService), nunca en
        // la BD, mismo criterio que Peripheral/Asignation/PeripheralAssignment (CasoTI es la
        // excepción: su foto se guarda en base64 directo en la fila, ver CasoTI.FotoBase64).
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
        public DesktopType DesktopType { get; set; }
        public OSVersion OSVersion { get; set; }
        public Ram Ram { get; set; }
        public Remote Remote { get; set; }
        public ICollection<Asignation> Asignations { get; set; } = new List<Asignation>();
        public ICollection<Maintenance> Maintenances { get; set; } = new List<Maintenance>();
        public ICollection<Peripheral> Peripherals { get; set; } = new List<Peripheral>();
        public ICollection<License> Licenses { get; set; } = new List<License>();
        public ICollection<SpecChangeLog> SpecChangeLogs { get; set; } = new List<SpecChangeLog>();
    }
}