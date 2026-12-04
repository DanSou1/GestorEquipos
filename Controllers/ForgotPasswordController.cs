using Gestor_Equipos.Services;
using GestorEquipos.Models.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Gestor_Equipos.Controllers
{
    // La política global en Program.cs es RequireAuthenticatedUser — [AllowAnonymous]
    // explícito es obligatorio aquí, igual que en LoginController/CasoTIRatingController,
    // o la petición nunca llega a la acción y termina redirigida a Login.
    [AllowAnonymous]
    public class ForgotPasswordController : Controller
    {
        private readonly IPasswordResetService _passwordResetService;

        public ForgotPasswordController(IPasswordResetService passwordResetService)
        {
            _passwordResetService = passwordResetService;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View(new ForgotPasswordRequestViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("password-reset")]
        public async Task<IActionResult> Index(ForgotPasswordRequestViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            try
            {
                await _passwordResetService.RequestPinAsync(
                    vm.Email,
                    email => Url.Action("Reset", "ForgotPassword", new { email }, Request.Scheme)!,
                    HttpContext.RequestAborted);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
                return View(vm);
            }

            // Siempre se redirige al mismo mensaje genérico, exista o no la cuenta con ese
            // correo (anti-enumeración), igual criterio que LoginController con credenciales
            // inválidas.
            return RedirectToAction(nameof(Sent));
        }

        [HttpGet]
        public IActionResult Sent()
        {
            return View();
        }

        [HttpGet]
        public IActionResult Reset(string? email)
        {
            return View(new ForgotPasswordResetViewModel { Email = email ?? string.Empty });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("password-reset")]
        public async Task<IActionResult> Reset(ForgotPasswordResetViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            var result = await _passwordResetService.ConfirmAsync(vm.Email, vm.Pin, vm.NewPassword, HttpContext.RequestAborted);

            switch (result)
            {
                case PasswordResetResult.Ok:
                    TempData["Success"] = "Contraseña actualizada correctamente. Ya puedes iniciar sesión.";
                    return RedirectToAction("Index", "Login");

                case PasswordResetResult.Expired:
                    ModelState.AddModelError(string.Empty, "El PIN expiró. Solicita uno nuevo.");
                    return View(vm);

                case PasswordResetResult.TooManyAttempts:
                    ModelState.AddModelError(string.Empty, "Demasiados intentos fallidos. Solicita un PIN nuevo.");
                    return View(vm);

                default:
                    ModelState.AddModelError(string.Empty, "Correo o PIN inválidos.");
                    return View(vm);
            }
        }
    }
}
