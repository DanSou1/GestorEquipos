using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    public enum SalaVirtualReservaEstado
    {
        Programada = 0,
        Cancelada = 1
    }

    // Reserva de sala virtual (reunión Zoom) sobre el pool de las 2 cuentas licenciadas
    // configuradas en Zoom:Accounts — ver SalaVirtualService.ReservarAsync. A diferencia de
    // CitaTI, el horario es libre (sin slots fijos), así que no hay índice único posible; la
    // única defensa contra condición de carrera es la transacción Serializable del servicio.
    public class SalaVirtualReserva
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(150)]
        public string Asunto { get; set; } = string.Empty;

        // Hora local de Colombia (sin offset), mismo criterio que CitaTI.FechaHora — la
        // conversión a UTC que exige la API de Zoom vive solo en ZoomMeetingClient/ColombiaTime.
        [Required]
        public DateTime FechaHoraInicio { get; set; }

        [Required]
        public int DurationMinutes { get; set; }

        [Required]
        public bool Grabar { get; set; }

        [Required]
        public SalaVirtualReservaEstado Estado { get; set; } = SalaVirtualReservaEstado.Programada;

        [Required]
        [MaxLength(100)]
        public string ZoomAccountEmail { get; set; } = string.Empty;

        [Required]
        public long ZoomMeetingId { get; set; }

        [Required]
        [MaxLength(500)]
        public string ZoomJoinUrl { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? ZoomPasscode { get; set; }

        [Required]
        public DateTime CreatedAtUtc { get; set; }

        [Required]
        [ForeignKey("CreatedByUsers")]
        public int CreatedByUsersId { get; set; }

        public Users CreatedByUsers { get; set; } = null!;
    }
}
