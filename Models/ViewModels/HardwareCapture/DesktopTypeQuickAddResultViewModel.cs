namespace GestorEquipos.Models.ViewModels.HardwareCapture
{
    // Respuesta de HardwareCaptureController.CrearTipoEquipo — lo que el JS necesita para agregar
    // la nueva opción al <select> sin recargar la página (mismo patrón que Cargo/QuickCreate).
    public class DesktopTypeQuickAddResultViewModel
    {
        public int DesktopTypeId { get; set; }
        public string Brand { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
    }
}
