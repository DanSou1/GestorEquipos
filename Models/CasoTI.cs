using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GestorEquipos.Models
{
    public enum CasoTIEstado
    {
        Abierto = 0,
        Resuelto = 1,
        // Se asigna con la acción explícita "Tomar caso" (CasoTIService.TakeAsync), separada de
        // postear una actualización — ver CasoTIUpdate. Agregado al final para no invalidar los
        // valores Abierto/Resuelto ya guardados en BD.
        EnProgreso = 2
    }

    // Caso de soporte TI atendido por un técnico. AreaSnapshot se copia de Users.Area?.Name
    // al crear el caso (nunca se vuelve a consultar) — mismo criterio que
    // Maintenance.SnapshotHolderArea, para que un cambio posterior de área de la persona no
    // reescriba en silencio el historial de casos ya registrados.
    public class CasoTI
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public DateOnly Fecha { get; set; }

        // Nullable: todo caso nace sin técnico asignado (sin importar quién lo crea) y solo se
        // llena cuando alguien lo resuelve (ver CasoTIService.ResolveAsync) — así "cualquier
        // técnico puede entrar y resolverlo" no depende de quién lo haya registrado.
        [ForeignKey("Tecnico")]
        public int? TecnicoUserSystemId { get; set; }

        [Required]
        [ForeignKey("Persona")]
        public int PersonaUserId { get; set; }

        [MaxLength(150)]
        public string? AreaSnapshot { get; set; }

        // Nullable en BD para no inventar datos falsos en casos ya existentes antes de este
        // campo; CasoTICreateViewModel.Asunto sí lo exige para casos nuevos.
        [MaxLength(150)]
        public string? Asunto { get; set; }

        [Required]
        [ForeignKey("TipoCaso")]
        public int TipoCasoId { get; set; }

        [MaxLength(4000)]
        public string? Notas { get; set; }

        [Required]
        public CasoTIEstado Estado { get; set; } = CasoTIEstado.Abierto;

        [Required]
        public DateTime CreatedAtUtc { get; set; }

        public DateTime? ResolvedAtUtc { get; set; }

        // Generado al resolver; se "gasta" (RatingSubmittedAtUtc) con el primer envío del
        // formulario público de calificación — ver CasoTIRatingController.
        public Guid? RatingToken { get; set; }
        public DateTime? RatingSubmittedAtUtc { get; set; }

        [Range(1, 5)]
        public int? RatingValue { get; set; }

        [MaxLength(1000)]
        public string? RatingComment { get; set; }

        // A diferencia de Desktop/Peripheral/Asignation/PeripheralAssignment (donde solo el
        // nombre de archivo vive en BD y los bytes van a disco vía IFileStorageService), la foto
        // de un CasoTI se guarda codificada en base64 directo en la fila: evita depender de un
        // volumen de disco compartido/Nginx para este flujo puntual (ver DEPLOYMENT.md, error 413
        // por client_max_body_size). PhotoProcessor ya comprime a JPEG <=1280px antes de
        // codificar, así que el tamaño final en base64 se mantiene acotado.
        public string? FotoBase64 { get; set; }

        [MaxLength(100)]
        public string? FotoContentType { get; set; }

        // Navigation properties
        public UserSystem? Tecnico { get; set; }
        public Users Persona { get; set; } = null!;
        public TipoCaso TipoCaso { get; set; } = null!;
    }
}
