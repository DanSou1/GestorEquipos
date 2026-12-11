using GestorEquipos.Models.ViewModels.HardwareCapture;

namespace Gestor_Equipos.Services
{
    public interface IHardwareCaptureService
    {
        Task<Guid> StartAsync(int actingUserSystemId, CancellationToken ct = default);

        Task CaptureAsync(HardwareCapturePayload payload, CancellationToken ct = default);

        Task<HardwareCaptureResultViewModel> GetResultAsync(Guid token, int actingUserSystemId, CancellationToken ct = default);

        // Alta rápida y estandarizada de DesktopType (Marca+Modelo) a partir de lo que el agente
        // detectó para este token — sin chequeo de expiración (el dato detectado no caduca para
        // este propósito). Lanza InvalidOperationException si el token no es del técnico actual o
        // si no hay un fabricante reconocido para sugerir.
        Task<DesktopTypeQuickAddResultViewModel> CreateDesktopTypeFromCaptureAsync(
            Guid token, int actingUserSystemId, CancellationToken ct = default);

        byte[] BuildInstallerScript(string baseUrl);
    }
}
