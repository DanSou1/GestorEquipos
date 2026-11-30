using System.Security.Claims;
using Gestor_Equipos.Data;
using Gestor_Equipos.Services;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models.ViewModels.Peripheral;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Gestor_Equipos.Controllers
{
    [Authorize(Roles = AuthBootstrapper.AllStaffRoles)]
    public class PeripheralController : Controller
    {
        private readonly IPeripheralService _peripheralService;
        private readonly IPeripheralAssignmentService _peripheralAssignmentService;
        private readonly MyDbContext _dbContext;

        public PeripheralController(IPeripheralService peripheralService, IPeripheralAssignmentService peripheralAssignmentService, MyDbContext dbContext)
        {
            _peripheralService = peripheralService;
            _peripheralAssignmentService = peripheralAssignmentService;
            _dbContext = dbContext;
        }

        public async Task<IActionResult> Index(int? peripheralTypeId, string? estado, string? search)
        {
            var all = await _peripheralService.GetInventoryAsync(HttpContext.RequestAborted);

            // PERF-01: GetInventoryStatsAsync() internally re-materializes the whole inventory —
            // compute the same totals from the list already loaded above instead of fetching twice.
            ViewBag.Stats = new PeripheralInventoryStatsViewModel
            {
                Total = all.Count,
                Activos = all.Count(i => i.Estado == "Activo"),
                Disponibles = all.Count(i => i.Estado == "Disponible"),
                Raes = all.Count(i => i.Estado == "Raes"),
                ByType = all
                    .GroupBy(i => i.TypeName)
                    .Select(g => new PeripheralTypeCountItem { TypeName = g.Key, Count = g.Count() })
                    .OrderByDescending(t => t.Count)
                    .ThenBy(t => t.TypeName)
                    .ToList()
            };
            ViewBag.TotalCount = all.Count;

            var items = all.AsEnumerable();

            if (peripheralTypeId.HasValue)
            {
                items = items.Where(p => p.PeripheralTypeId == peripheralTypeId.Value);
            }

            if (!string.IsNullOrWhiteSpace(estado))
            {
                items = items.Where(p => p.Estado == estado);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                items = items.Where(p =>
                    p.Brand.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    p.Model.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    p.DesktopName.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                    (p.Serial is not null && p.Serial.Contains(search, StringComparison.OrdinalIgnoreCase)));
            }

            ViewBag.PeripheralTypeFiltro = peripheralTypeId;
            ViewBag.EstadoFiltro = estado;
            ViewBag.SearchTerm = search;
            ViewBag.PeripheralTypes = new SelectList(await _dbContext.PeripheralTypes.OrderBy(t => t.Name).ToListAsync(HttpContext.RequestAborted), "Id", "Name", peripheralTypeId);

            return View(items.ToList());
        }

        public async Task<IActionResult> Details(int id)
        {
            var detail = await _peripheralService.GetDetailAsync(id, HttpContext.RequestAborted);
            if (detail is null)
            {
                return NotFound();
            }

            ViewBag.Error = TempData["Error"];
            return View(detail);
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        public async Task<IActionResult> Create(int desktopId)
        {
            await PopulateTypesAsync();
            return View(new PeripheralCreateViewModel { DesktopId = desktopId });
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(20_000_000)]
        public async Task<IActionResult> Create(PeripheralCreateViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                await PopulateTypesAsync();
                return View(vm);
            }

            try
            {
                await _peripheralService.AddAsync(vm, HttpContext.RequestAborted);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateTypesAsync();
                return View(vm);
            }

            return RedirectToAction("Details", "Desktop", new { id = vm.DesktopId });
        }

        [Authorize(Roles = AuthBootstrapper.AdministradorRoleName)]
        public async Task<IActionResult> Edit(int id)
        {
            var peripheral = await _peripheralService.GetByIdAsync(id);
            if (peripheral is null)
            {
                return NotFound();
            }

            await PopulateTypesAsync();
            if (peripheral.DesktopId is null)
            {
                await PopulateDesktopsAsync();
            }
            return View(new PeripheralEditViewModel
            {
                Id = peripheral.Id,
                DesktopId = peripheral.DesktopId,
                PeripheralTypeId = peripheral.PeripheralTypeId,
                Brand = peripheral.Brand,
                Model = peripheral.Model,
                Serial = peripheral.Serial
            });
        }

        [Authorize(Roles = AuthBootstrapper.AdministradorRoleName)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, PeripheralEditViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                await PopulateTypesAsync();
                if (!vm.DesktopId.HasValue)
                {
                    await PopulateDesktopsAsync();
                }
                return View(vm);
            }

            try
            {
                await _peripheralService.UpdateAsync(id, vm);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateTypesAsync();
                if (!vm.DesktopId.HasValue)
                {
                    await PopulateDesktopsAsync();
                }
                return View(vm);
            }

            return vm.DesktopId.HasValue
                ? RedirectToAction("Details", "Desktop", new { id = vm.DesktopId.Value })
                : RedirectToAction(nameof(Details), new { id });
        }

        [Authorize(Roles = AuthBootstrapper.AdministradorRoleName)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int? desktopId, string adminPassword)
        {
            try
            {
                await _peripheralService.DeleteAsync(id, GetCurrentUserSystemId(), adminPassword);
            }
            catch (InvalidOperationException ex)
            {
                TempData["Error"] = ex.Message;
            }

            return desktopId.HasValue
                ? RedirectToAction("Details", "Desktop", new { id = desktopId.Value })
                : RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        public async Task<IActionResult> Reassign(int peripheralId)
        {
            await PopulateReassignDropdownAsync(peripheralId);
            return View();
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(20_000_000)]
        public async Task<IActionResult> Reassign(int peripheralId, int userId, IFormFile? foto, IFormFile? fotoNovedad, string? novedadDescripcion)
        {
            try
            {
                await _peripheralAssignmentService.AssignAsync(peripheralId, userId, foto, fotoNovedad, novedadDescripcion, HttpContext.RequestAborted);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                await PopulateReassignDropdownAsync(peripheralId, userId);
                return View();
            }

            return RedirectToAction(nameof(Details), new { id = peripheralId });
        }

        [Authorize(Roles = AuthBootstrapper.AdminOrTecnicoRoles)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(20_000_000)]
        public async Task<IActionResult> RetireToRaes(int id, IFormFile? foto, IFormFile? fotoNovedad, string? novedadDescripcion)
        {
            await _peripheralService.RetireToRaesAsync(id, foto, fotoNovedad, novedadDescripcion, HttpContext.RequestAborted);
            return RedirectToAction(nameof(Details), new { id });
        }

        // Nunca se sirve vía UseStaticFiles (el archivo vive fuera de wwwroot) — igual criterio
        // que DesktopController.Foto/AsignacionFoto.
        public async Task<IActionResult> Foto(int id, bool novedad = false)
        {
            var result = await _peripheralService.GetFotoAsync(id, novedad, HttpContext.RequestAborted);
            if (result is null)
            {
                return NotFound();
            }

            return File(result.Value.Content, result.Value.ContentType);
        }

        public async Task<IActionResult> AssignmentFoto(int assignmentId, bool novedad = false)
        {
            var result = await _peripheralAssignmentService.GetFotoAsync(assignmentId, novedad, HttpContext.RequestAborted);
            if (result is null)
            {
                return NotFound();
            }

            return File(result.Value.Content, result.Value.ContentType);
        }

        private async Task PopulateTypesAsync()
        {
            ViewBag.PeripheralTypes = new SelectList(await _dbContext.PeripheralTypes.OrderBy(t => t.Name).ToListAsync(), "Id", "Name");
        }

        // LOG-12: orphaned peripherals (DesktopId null, e.g. after their Desktop was deleted)
        // had no path back onto an active equipo from this module — only this dropdown when
        // the peripheral is currently unassigned.
        private async Task PopulateDesktopsAsync()
        {
            ViewBag.Desktops = new SelectList(
                await _dbContext.Desktops.Where(d => d.Estado).OrderBy(d => d.NameDesktop).ToListAsync(),
                "Id", "NameDesktop");
        }

        private async Task PopulateReassignDropdownAsync(int peripheralId, int? selectedUserId = null)
        {
            ViewBag.PeripheralId = peripheralId;
            var users = await _dbContext.Users
                .Where(u => u.Email != AuthBootstrapper.RaesUserEmail && u.Activo)
                .OrderBy(u => u.Name).ThenBy(u => u.LastName)
                .Select(u => new { u.Id, FullName = u.Name + " " + u.LastName })
                .ToListAsync();

            ViewBag.Users = new SelectList(users, "Id", "FullName", selectedUserId);
        }

        private int GetCurrentUserSystemId()
        {
            var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.Parse(claim!);
        }
    }
}
