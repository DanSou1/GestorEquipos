using System.Security.Claims;
using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models.ViewModels.SalaVirtual;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gestor_Equipos.Controllers
{
    // Controller separado de SalasJuntasController (presencial, sin tocar) porque aquí el
    // Auditor sí necesita acceso de solo lectura y [Authorize] de clase+método se combina con
    // AND, nunca con OR — no hay forma de ampliar el acceso de un método sin cambiar la clase.
    [Authorize(Roles = "Colaborador,Auditor")]
    public class SalaVirtualController : Controller
    {
        private readonly ISalaVirtualService _salaVirtualService;

        public SalaVirtualController(ISalaVirtualService salaVirtualService)
        {
            _salaVirtualService = salaVirtualService;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.Error = TempData["Error"];
            ViewBag.Success = TempData["Success"];
            var vm = await _salaVirtualService.GetDisponibilidadAsync(GetCurrentUsersId(), GetCurrentRole(), ct: HttpContext.RequestAborted);
            return View(vm);
        }

        [Authorize(Roles = AuthBootstrapper.ColaboradorRoleName)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reservar(SalaVirtualReservarViewModel vm)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    await _salaVirtualService.ReservarAsync(vm, GetCurrentUsersId(), HttpContext.RequestAborted);
                    TempData["Success"] = "Sala virtual reservada correctamente.";
                    return RedirectToAction(nameof(Index));
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(string.Empty, ex.Message);
                }
            }

            var agenda = await _salaVirtualService.GetDisponibilidadAsync(GetCurrentUsersId(), GetCurrentRole(), ct: HttpContext.RequestAborted);
            return View(nameof(Index), agenda);
        }

        [Authorize(Roles = AuthBootstrapper.ColaboradorRoleName)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(int id)
        {
            try
            {
                await _salaVirtualService.CancelarAsync(id, GetCurrentUsersId(), HttpContext.RequestAborted);
                TempData["Success"] = "Reserva cancelada.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        private int GetCurrentUsersId()
        {
            var claim = User.FindFirst("UserId")?.Value;
            return int.Parse(claim!);
        }

        private string GetCurrentRole()
        {
            if (User.IsInRole(AuthBootstrapper.ColaboradorRoleName)) return AuthBootstrapper.ColaboradorRoleName;
            return AuthBootstrapper.AuditorRoleName;
        }
    }
}
