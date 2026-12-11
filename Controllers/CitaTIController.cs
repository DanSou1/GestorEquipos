using System.Security.Claims;
using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gestor_Equipos.Controllers
{
    // Thin-controller: la autorización real (scope de Colaborador/Auditor, flag del tipo de
    // caso, validez del horario, concurrencia del slot) vive en CitaTIService.
    [Authorize]
    public class CitaTIController : Controller
    {
        private readonly ICitaTIService _citaTIService;

        public CitaTIController(ICitaTIService citaTIService)
        {
            _citaTIService = citaTIService;
        }

        public async Task<IActionResult> Agendar(int casoId)
        {
            try
            {
                var vm = await _citaTIService.GetAvailableSlotsAsync(casoId, GetCurrentUsersId(), GetCurrentRole(), ct: HttpContext.RequestAborted);
                return View(vm);
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
                return RedirectToAction("Details", "CasoTI", new { id = casoId });
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Agendar(int casoId, DateTime fechaHora)
        {
            try
            {
                await _citaTIService.ScheduleAsync(
                    casoId, fechaHora, GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(),
                    caseId => Url.Action("Details", "CasoTI", new { id = caseId }, Request.Scheme)!,
                    HttpContext.RequestAborted);

                TempData["Success"] = "Cita agendada correctamente. Te enviamos la confirmación por correo.";
                return RedirectToAction("Details", "CasoTI", new { id = casoId });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                try
                {
                    var vm = await _citaTIService.GetAvailableSlotsAsync(casoId, GetCurrentUsersId(), GetCurrentRole(), ct: HttpContext.RequestAborted);
                    return View(vm);
                }
                catch (InvalidOperationException exReload)
                {
                    TempData["Error"] = exReload.Message;
                    return RedirectToAction("Details", "CasoTI", new { id = casoId });
                }
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancelar(int citaId, int casoId)
        {
            try
            {
                await _citaTIService.CancelAsync(
                    citaId, GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(),
                    caseId => Url.Action("Details", "CasoTI", new { id = caseId }, Request.Scheme)!,
                    HttpContext.RequestAborted);
                TempData["Success"] = "Cita cancelada.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction("Details", "CasoTI", new { id = casoId });
        }

        // Disponibilidad semanal para el toggle opcional de CasoTI/Create.cshtml, donde el caso
        // aún no existe. Lectura pura, sin antiforgery.
        public async Task<IActionResult> WeekAvailability(DateOnly? week = null)
        {
            try
            {
                var vm = await _citaTIService.GetWeekAvailabilityAsync(
                    week ?? DateOnly.FromDateTime(DateTime.Now), GetCurrentRole(), HttpContext.RequestAborted);
                return Json(vm);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        public async Task<IActionResult> Agenda()
        {
            var vm = await _citaTIService.GetAgendaAsync(ct: HttpContext.RequestAborted);
            return View(vm);
        }

        private int GetCurrentUserSystemId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.Parse(claim!);
        }

        private int GetCurrentUsersId()
        {
            var claim = User.FindFirst("UserId")?.Value;
            return int.Parse(claim!);
        }

        private string GetCurrentRole()
        {
            if (User.IsInRole(AuthBootstrapper.AdministradorRoleName)) return AuthBootstrapper.AdministradorRoleName;
            if (User.IsInRole(AuthBootstrapper.TecnicoSistemasRoleName)) return AuthBootstrapper.TecnicoSistemasRoleName;
            if (User.IsInRole(AuthBootstrapper.ColaboradorRoleName)) return AuthBootstrapper.ColaboradorRoleName;
            return AuthBootstrapper.AuditorRoleName;
        }
    }
}
