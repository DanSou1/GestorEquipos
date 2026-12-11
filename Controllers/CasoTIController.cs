using System.Security.Claims;
using Gestor_Equipos.Data;
using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models.ViewModels.CasoTI;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Gestor_Equipos.Controllers
{
    [Authorize]
    public class CasoTIController : Controller
    {
        private readonly ICasoTIService _casoTIService;
        private readonly IUserAdminService _userAdminService;
        private readonly MyDbContext _dbContext;

        public CasoTIController(ICasoTIService casoTIService, IUserAdminService userAdminService, MyDbContext dbContext)
        {
            _casoTIService = casoTIService;
            _userAdminService = userAdminService;
            _dbContext = dbContext;
        }

        public async Task<IActionResult> Index([FromQuery] CasoTIIndexFilterViewModel filter)
        {
            ViewBag.Error = TempData["Error"];
            ViewBag.Success = TempData["Success"];
            var vm = await _casoTIService.GetIndexAsync(GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(), filter, HttpContext.RequestAborted);

            if (CanFilterByTecnico())
            {
                ViewBag.TecnicoOptions = await GetTecnicoSelectListAsync();
            }

            ViewBag.TipoCasoOptions = new SelectList(await _dbContext.TiposCaso.OrderBy(t => t.Nombre).ToListAsync(), "Id", "Nombre");
            ViewBag.Filter = filter;
            return View(vm);
        }

        public async Task<IActionResult> Create()
        {
            await PopulateCreateDropdownsAsync();
            return View(new CasoTICreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        // Margen por encima de CasoTIService.MaxFotoUploadBytes (2 MB): esto es la defensa bruta
        // contra bodies absurdamente grandes, no la regla de negocio — esa vive en el servicio,
        // con su propio mensaje amigable. El margen evita rechazar por overhead de multipart/
        // otros campos de texto una foto que sí cumple el límite real de 2 MB.
        [RequestSizeLimit(3_000_000)]
        public async Task<IActionResult> Create(CasoTICreateViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                await PopulateCreateDropdownsAsync();
                return View(vm);
            }

            try
            {
                var id = await _casoTIService.CreateAsync(
                    vm, GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(),
                    caseId => Url.Action("Details", "CasoTI", new { id = caseId }, Request.Scheme)!,
                    HttpContext.RequestAborted);

                var requiereAgendarCita = await _dbContext.TiposCaso
                    .Where(t => t.Id == vm.TipoCasoId)
                    .Select(t => t.RequiereAgendarCita)
                    .SingleOrDefaultAsync(HttpContext.RequestAborted);

                // Si ya se agendó por el toggle opcional (vm.CitaFechaHora), no hace falta el
                // modal de confirmación del flujo obligatorio — la cita ya quedó guardada.
                if (requiereAgendarCita && !vm.CitaFechaHora.HasValue)
                {
                    // Flag de una sola vez: TempData se consume automáticamente al leerse en
                    // Details, así que recargar (F5) ya no vuelve a mostrar el modal.
                    TempData["MostrarModalAgendarCita"] = true;
                }

                return RedirectToAction(nameof(Details), new { id });
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateCreateDropdownsAsync();
                return View(vm);
            }
        }

        public async Task<IActionResult> Details(int id)
        {
            ViewBag.Error = TempData["Error"];
            ViewBag.Success = TempData["Success"];
            ViewBag.MostrarModalAgendarCita = TempData["MostrarModalAgendarCita"];
            var vm = await _casoTIService.GetDetailAsync(id, GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(), HttpContext.RequestAborted);
            if (vm is null)
            {
                return NotFound();
            }

            return View(vm);
        }

        // Nunca se sirve vía UseStaticFiles (el archivo vive fuera de wwwroot) — esta acción
        // revalida el mismo scoping de autorización que GetDetailAsync antes de devolver bytes.
        public async Task<IActionResult> Foto(int id)
        {
            var result = await _casoTIService.GetFotoAsync(id, GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(), HttpContext.RequestAborted);
            if (result is null)
            {
                return NotFound();
            }

            return File(result.Value.Content, result.Value.ContentType);
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(int id, string notas)
        {
            try
            {
                await _casoTIService.ResolveAsync(
                    id,
                    notas,
                    GetCurrentUserSystemId(),
                    GetCurrentRole(),
                    token => Url.Action("Index", "CasoTIRating", new { token }, Request.Scheme)!,
                    HttpContext.RequestAborted);
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Take(int id)
        {
            try
            {
                await _casoTIService.TakeAsync(
                    id, GetCurrentUserSystemId(), GetCurrentRole(),
                    caseId => Url.Action("Details", "CasoTI", new { id = caseId }, Request.Scheme)!,
                    HttpContext.RequestAborted);
                TempData["Success"] = "Tomaste este caso.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // Bare [Authorize]: el servicio valida el permiso real (Admin/Técnico o el Colaborador
        // dueño del caso), igual criterio que Delete.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddUpdate(int id, string mensaje)
        {
            try
            {
                await _casoTIService.AddUpdateAsync(
                    id, mensaje, GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(),
                    caseId => Url.Action("Details", "CasoTI", new { id = caseId }, Request.Scheme)!,
                    HttpContext.RequestAborted);
                TempData["Success"] = "Actualización agregada.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Details), new { id });
        }

        // Cualquier rol puede llegar aquí (un Colaborador debe poder borrar su propio caso) —
        // la verificación real de dueño/estado vive en CasoTIService.DeleteAsync.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                await _casoTIService.DeleteAsync(id, GetCurrentUsersId(), HttpContext.RequestAborted);
                TempData["Success"] = "Caso eliminado.";
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Estadisticas(CasoTIGranularidad granularidad = CasoTIGranularidad.Mes, int? mes = null, int? anio = null, int? tecnicoId = null)
        {
            var vm = await _casoTIService.GetStatsAsync(
                GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(), tecnicoId, granularidad, mes, anio, HttpContext.RequestAborted);

            if (CanFilterByTecnico())
            {
                ViewBag.TecnicoFiltro = tecnicoId;
                ViewBag.TecnicoOptions = await GetTecnicoSelectListAsync();
            }

            return View(vm);
        }

        public async Task<IActionResult> Calificaciones(int? tecnicoId = null)
        {
            var vm = await _casoTIService.GetRatingsAsync(GetCurrentUserSystemId(), GetCurrentUsersId(), GetCurrentRole(), tecnicoId, HttpContext.RequestAborted);

            if (CanFilterByTecnico())
            {
                ViewBag.TecnicoFiltro = tecnicoId;
                ViewBag.TecnicoOptions = await GetTecnicoSelectListAsync();
            }

            return View(vm);
        }

        private bool CanFilterByTecnico() =>
            User.IsInRole(AuthBootstrapper.AdministradorRoleName) || User.IsInRole(AuthBootstrapper.TecnicoSistemasRoleName);

        private async Task PopulateCreateDropdownsAsync()
        {
            if (User.IsInRole(AuthBootstrapper.ColaboradorRoleName))
            {
                // El Colaborador no elige persona: el servicio la fuerza a sí mismo.
                ViewBag.TipoCasoOptions = new SelectList(
                    await _dbContext.TiposCaso.OrderBy(t => t.Nombre).ToListAsync(), "Id", "Nombre");
                return;
            }

            // Solo personas "normales" (sin cuenta de personal, sin contar RAES/"sin asignar"):
            // misma definición canónica que UserAdminService.GetAllAsync.
            var personas = await _userAdminService.GetAllAsync(includeInactive: false, HttpContext.RequestAborted);
            ViewBag.PersonaOptions = new SelectList(
                personas
                    .OrderBy(u => u.Name).ThenBy(u => u.LastName)
                    .Select(u => new { u.Id, Nombre = $"{u.Name} {u.LastName}" }),
                "Id", "Nombre");

            ViewBag.TipoCasoOptions = new SelectList(
                await _dbContext.TiposCaso.OrderBy(t => t.Nombre).ToListAsync(),
                "Id", "Nombre");
        }

        private async Task<SelectList> GetTecnicoSelectListAsync()
        {
            var tecnicos = await _dbContext.UserSystems
                .Include(us => us.Rol)
                .Include(us => us.User)
                .Where(us => us.Rol.Name == AuthBootstrapper.AdministradorRoleName || us.Rol.Name == AuthBootstrapper.TecnicoSistemasRoleName)
                .OrderBy(us => us.User.Name)
                .Select(us => new { us.Id, Nombre = us.User.Name + " " + us.User.LastName })
                .ToListAsync();

            return new SelectList(tecnicos, "Id", "Nombre");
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
