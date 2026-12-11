using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace GestorEquipos.Models.ViewModels.CasoTI
{
    public class CasoTICreateViewModel
    {
        [Required(ErrorMessage = "El asunto es obligatorio.")]
        [MaxLength(150)]
        public string Asunto { get; set; } = string.Empty;

        [Display(Name = "Foto (opcional)")]
        public IFormFile? Foto { get; set; }

        // Ignorado para un Colaborador: el servicio fuerza PersonaUserId al propio actor
        // (nunca confiar en lo que mande el cliente). Requerido cuando crea Admin/Técnico.
        public int? PersonaUserId { get; set; }

        [Required(ErrorMessage = "Selecciona el tipo de caso.")]
        public int TipoCasoId { get; set; }

        [MaxLength(4000)]
        public string? Notas { get; set; }

        // Opcional: si el colaborador activó el slider de "agendar cita" y eligió una franja en
        // el modal de la grilla semanal, viaja aquí como campo oculto. Null = flujo normal sin
        // cita (a disponibilidad de los técnicos). Deliberadamente independiente de
        // TipoCaso.RequiereAgendarCita — este camino funciona para cualquier tipo de caso.
        public DateTime? CitaFechaHora { get; set; }
    }
}
