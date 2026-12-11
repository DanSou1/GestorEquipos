namespace GestorEquipos.Models.ViewModels.HardwareCapture
{
    // Cuerpo que postea agente.ps1 (instalado localmente en la PC del técnico) a
    // HardwareCaptureController.Captura. Todos los campos son nullable y se toleran ausentes —
    // así un cambio futuro de contrato no rompe agentes ya instalados en equipos (ver
    // HardwareCaptureService.CaptureAsync).
    public class HardwareCapturePayload
    {
        public string? Token { get; set; }
        public string? NombreEquipo { get; set; }
        public string? TipoEquipo { get; set; }
        public string? Marca { get; set; }
        public string? Modelo { get; set; }
        public string? Serial { get; set; }
        public string? Procesador { get; set; }
        public long? MemoriaRamBytes { get; set; }
        public int? MemoriaRamTipoSmbios { get; set; }
        public int? AlmacenamientoTotalGB { get; set; }
        public string? AlmacenamientoMediaType { get; set; }
        public string? AlmacenamientoBusType { get; set; }
        public string? SistemaOperativo { get; set; }
        public bool? TieneBateria { get; set; }
        public string? DireccionIPv4 { get; set; }
        public bool? IpEsEstatica { get; set; }
    }
}
