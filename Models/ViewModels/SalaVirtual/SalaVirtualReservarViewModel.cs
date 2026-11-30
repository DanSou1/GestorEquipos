using System.ComponentModel.DataAnnotations;

namespace GestorEquipos.Models.ViewModels.SalaVirtual
{
    public class SalaVirtualReservarViewModel
    {
        [Required(ErrorMessage = "El asunto es obligatorio.")]
        [MaxLength(150)]
        public string Asunto { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona fecha y hora de inicio.")]
        public DateTime FechaHoraInicio { get; set; }

        [Required]
        [Range(1, 480, ErrorMessage = "La duración debe estar entre 1 y 480 minutos.")]
        public int DurationMinutes { get; set; }

        public bool Grabar { get; set; }
    }
}
