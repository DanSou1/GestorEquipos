using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace GestorEquipos.Models.ViewModels.Peripheral
{
    public class PeripheralCreateViewModel
    {
        [Required]
        public int DesktopId { get; set; }

        [Required(ErrorMessage = "Selecciona el tipo de periférico.")]
        public int PeripheralTypeId { get; set; }

        [Required(ErrorMessage = "La marca es obligatoria.")]
        [MaxLength(100)]
        public string Brand { get; set; } = string.Empty;

        [Required(ErrorMessage = "El modelo es obligatorio.")]
        [MaxLength(100)]
        public string Model { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Serial { get; set; }

        [Display(Name = "Foto (opcional)")]
        public IFormFile? Foto { get; set; }

        [Display(Name = "Foto de novedad (opcional)")]
        public IFormFile? FotoNovedad { get; set; }

        [MaxLength(300)]
        [Display(Name = "Descripción de la novedad (opcional)")]
        public string? NovedadDescripcion { get; set; }
    }
}
