using System.Security.Claims;
using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models.ViewModels.HardwareCapture;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gestor_Equipos.Controllers
{
    // Las primeras tres acciones las usa el técnico desde el navegador (sesión autenticada
    // normal); Captura la invoca el agente local vía PowerShell (sin cookie de sesión), por eso
    // necesita su propio [AllowAnonymous] de método pese a que la clase exige auth.
    [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
    public class HardwareCaptureController : Controller
    {
        private readonly IHardwareCaptureService _hardwareCaptureService;

        public HardwareCaptureController(IHardwareCaptureService hardwareCaptureService)
        {
            _hardwareCaptureService = hardwareCaptureService;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Iniciar(CancellationToken ct)
        {
            var token = await _hardwareCaptureService.StartAsync(GetCurrentUserSystemId(), ct);
            return Json(new { token });
        }

        public async Task<IActionResult> Resultado(Guid token, CancellationToken ct)
        {
            var result = await _hardwareCaptureService.GetResultAsync(token, GetCurrentUserSystemId(), ct);
            return Json(result);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CrearTipoEquipo(Guid token, CancellationToken ct)
        {
            try
            {
                var result = await _hardwareCaptureService.CreateDesktopTypeFromCaptureAsync(token, GetCurrentUserSystemId(), ct);
                return Json(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        public IActionResult Instalador()
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var bytes = _hardwareCaptureService.BuildInstallerScript(baseUrl);
            return File(bytes, "application/octet-stream", "instalar-agente-exro.bat");
        }

        // La política global en Program.cs es RequireAuthenticatedUser — [AllowAnonymous]
        // explícito es obligatorio aquí, igual que en LoginController/CasoTIRatingController, o
        // la petición del agente (que no tiene cookie de sesión) nunca llega a la acción.
        [AllowAnonymous]
        [HttpPost]
        [EnableRateLimiting("hw-capture")]
        public async Task<IActionResult> Captura([FromBody] HardwareCapturePayload payload, CancellationToken ct)
        {
            // Siempre 200, incluso con token inválido/expirado/ya capturado — no revela a quien
            // esté probando si un token existe, y un reintento de red del agente nunca falla.
            await _hardwareCaptureService.CaptureAsync(payload, ct);
            return Ok();
        }

        private int GetCurrentUserSystemId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.Parse(claim!);
        }
    }
}
