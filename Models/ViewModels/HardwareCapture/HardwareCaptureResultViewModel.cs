using System.Text.Json.Serialization;

namespace GestorEquipos.Models.ViewModels.HardwareCapture
{
    public enum HardwareCaptureStatus
    {
        Esperando,
        Listo,
        Expirado,
        NoEncontrado
    }

    // Resultado ya resuelto contra los catálogos (ProcessorCatalog/DiskCatalog/DesktopTypes/
    // OSVersions/Rams) que consume el JS de Desktop/Create.cshtml — nunca texto crudo, el
    // navegador solo asigna valores, todo el matching vive en HardwareCaptureService.
    public class HardwareCaptureResultViewModel
    {
        // JsonStringEnumConverter solo en estas dos propiedades (no un cambio global de
        // serialización) — el repo no configura enums como string por defecto en ningún otro
        // lado, así que el JS que consume esto necesita el nombre, no el valor numérico.
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public HardwareCaptureStatus Status { get; set; }

        public string? NameDesktop { get; set; }
        public string? Serial { get; set; }

        public string? ProcessorBrand { get; set; }
        public string? ProcessorFamily { get; set; }
        public string? ProcessorSeries { get; set; }
        public string? ProcessorGen { get; set; }

        public string? DiskType { get; set; }
        public string? DiskCapacity { get; set; }

        public int? DesktopTypeId { get; set; }
        public string? DesktopTypeBrand { get; set; }

        // Poblados solo cuando DesktopTypeId no matcheó pero sí se pudo normalizar un fabricante
        // reconocido + un modelo no-placeholder — el JS los usa para ofrecer el botón de
        // "agregar al catálogo" (HardwareCaptureController.CrearTipoEquipo).
        public string? SuggestedDesktopTypeBrand { get; set; }
        public string? SuggestedDesktopTypeModel { get; set; }

        public int? OSVersionId { get; set; }

        public int? RamId { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter))]
        public GestorEquipos.Models.RamType? RamType { get; set; }

        // Poblado solo si el agente detectó IP fija (no DHCP) — acción "bonus" condicional, no
        // cuenta en FieldsMatchedCount/FieldsTotalCount (la mayoría de equipos están en DHCP, no
        // tendría sentido que eso se viera como un campo "incompleto").
        public string? RemoteIPAddress { get; set; }

        public int FieldsMatchedCount { get; set; }
        public int FieldsTotalCount { get; set; }
    }
}
