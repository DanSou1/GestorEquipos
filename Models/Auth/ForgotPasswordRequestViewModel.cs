using System.ComponentModel.DataAnnotations;

namespace GestorEquipos.Models.Auth
{
    public class ForgotPasswordRequestViewModel
    {
        [Required(ErrorMessage = "El correo es obligatorio.")]
        [EmailAddress(ErrorMessage = "Correo inválido.")]
        [Display(Name = "Correo electrónico")]
        public string Email { get; set; } = string.Empty;
    }
}
