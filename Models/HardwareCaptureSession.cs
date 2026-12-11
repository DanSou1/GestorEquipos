using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    // Sesión efímera de un solo uso para el agente local de detección de hardware
    // (HardwareCaptureController/HardwareCaptureService): el técnico genera un Token al abrir
    // Desktop/Create, el agente PowerShell instalado en esa PC lo postea con las specs detectadas
    // (CapturedAtUtc), y el navegador lo lee una vez para prellenar el formulario (ConsumedAtUtc).
    // Mismo patrón que CasoTI.RatingToken: índice único simple, el token nunca se borra, solo se
    // marca usado. Las filas se acumulan sin job de limpieza (no hay IHostedService en el repo),
    // igual criterio que CasoTIUpdate.
    public class HardwareCaptureSession
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public Guid Token { get; set; }

        [Required]
        [ForeignKey("GeneratedByUserSystem")]
        public int GeneratedByUserSystemId { get; set; }

        [Required]
        public DateTime CreatedAtUtc { get; set; }

        // Null hasta que el agente local postea los datos detectados.
        public DateTime? CapturedAtUtc { get; set; }

        // Se marca la primera vez que GetResultAsync devuelve datos con éxito — no invalida el
        // resultado (permite releer si el polling del navegador llega una vez más por una carrera
        // de red), solo registra que ya fue consumido al menos una vez.
        public DateTime? ConsumedAtUtc { get; set; }

        // Datos crudos reportados por el agente — nunca se guardan ya "resueltos" a catálogo:
        // el matching se recalcula en cada lectura (ver HardwareCaptureService.GetResultAsync),
        // así una mejora futura al matching aplica sin tocar filas viejas.
        [MaxLength(50)]
        public string? DetectedNombreEquipo { get; set; }

        [MaxLength(20)]
        public string? DetectedTipoEquipo { get; set; }

        [MaxLength(100)]
        public string? DetectedMarca { get; set; }

        [MaxLength(100)]
        public string? DetectedModelo { get; set; }

        [MaxLength(100)]
        public string? DetectedSerial { get; set; }

        [MaxLength(200)]
        public string? DetectedProcesador { get; set; }

        public int? DetectedMemoriaRamGB { get; set; }

        [MaxLength(10)]
        public string? DetectedMemoriaRamTipo { get; set; }

        public int? DetectedAlmacenamientoGB { get; set; }

        // MediaType ("HDD"/"SSD"/"Unspecified") y BusType ("NVMe"/"SATA"/...) de Get-PhysicalDisk
        // se guardan por separado porque DiskCatalog.TryMatchDetected necesita ambos para
        // distinguir "SSD (SATA)" de "SSD M.2 (NVMe)".
        [MaxLength(20)]
        public string? DetectedAlmacenamientoMediaType { get; set; }

        [MaxLength(20)]
        public string? DetectedAlmacenamientoBusType { get; set; }

        [MaxLength(100)]
        public string? DetectedSistemaOperativo { get; set; }

        [MaxLength(45)]
        public string? DetectedIPv4 { get; set; }

        public bool? DetectedIPv4EsEstatica { get; set; }

        public UserSystem GeneratedByUserSystem { get; set; } = null!;
    }
}
