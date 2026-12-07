using System.ComponentModel.DataAnnotations;
using GestorEquipos.Models;
using GestorEquipos.Models.Catalogs;
using GestorEquipos.Models.ViewModels;
using Microsoft.AspNetCore.Http;

namespace GestorEquipos.Models.ViewModels.Desktop
{
    public class DesktopCreateViewModel : IValidatableObject
    {
        [Required(ErrorMessage = "El nombre del equipo es obligatorio.")]
        [MaxLength(50)]
        public string NameDesktop { get; set; } = string.Empty;

        [Required(ErrorMessage = "El serial es obligatorio.")]
        [MaxLength(50)]
        public string SerialNumber { get; set; } = string.Empty;

        // Processor/Disk ya no se capturan como texto libre: Validate() los calcula a partir
        // de los selects en cascada de abajo (catálogo fijo en ProcessorCatalog/DiskCatalog),
        // para que no existan dos registros "parecidos pero no iguales" por mayúsculas, orden
        // u otra variación del técnico. Sin [Required]/[MaxLength] porque no son campos del
        // formulario — IDesktopService sigue leyendo estas dos propiedades sin cambios.
        public string Processor { get; set; } = string.Empty;

        public string Disk { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona la marca del procesador.")]
        public string ProcessorBrand { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona la familia del procesador.")]
        public string ProcessorFamily { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona la serie del procesador.")]
        public string ProcessorSeries { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona la generación del procesador.")]
        public string ProcessorGen { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona el tipo de disco.")]
        public string DiskType { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona la capacidad del disco.")]
        public string DiskCapacity { get; set; } = string.Empty;

        [Required(ErrorMessage = "Selecciona la marca y el modelo del equipo.")]
        public int DesktopTypeId { get; set; }

        [Required(ErrorMessage = "Selecciona el sistema operativo.")]
        public int OSVersionId { get; set; }

        [Required(ErrorMessage = "Selecciona el tipo de RAM.")]
        public RamType RamType { get; set; }

        [Required(ErrorMessage = "Selecciona la RAM.")]
        public int RamId { get; set; }

        // null/"" (ninguno), "new" (crear acceso remoto nuevo), o "keep" (mantener el
        // acceso remoto actual del equipo — solo válido en edición).
        // Nullable a propósito: un string no-nullable con NRT habilitado hace que
        // ASP.NET Core infiera un [Required] implícito (client + server side), lo que
        // bloquearía la opción "-- Ninguno --" (value=""). La validación real vive en
        // Validate() más abajo, que trata null igual que "".
        public string? RemoteSelection { get; set; } = "";

        public RemoteConnectionType? NewRemoteConnectionType { get; set; }

        [MaxLength(50)]
        public string? NewRemoteIPAddress { get; set; }

        [MaxLength(10)]
        public string? NewRemotePort { get; set; }

        [MaxLength(150)]
        public string? NewRemoteUsername { get; set; }

        [MaxLength(200)]
        public string? NewRemotePassword { get; set; }

        [MaxLength(200)]
        public string? NewRemoteAppDescription { get; set; }

        [Display(Name = "Foto (opcional)")]
        public IFormFile? Foto { get; set; }

        [Display(Name = "Foto de novedad (opcional)")]
        public IFormFile? FotoNovedad { get; set; }

        [MaxLength(300)]
        [Display(Name = "Descripción de la novedad (opcional)")]
        public string? NovedadDescripcion { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!ProcessorCatalog.IsValid(ProcessorBrand, ProcessorFamily, ProcessorSeries, ProcessorGen))
            {
                yield return new ValidationResult(
                    "Selecciona una combinación válida de marca, familia, serie y generación del procesador.",
                    new[] { nameof(ProcessorSeries) });
            }
            else
            {
                Processor = ProcessorCatalog.BuildLabel(ProcessorBrand, ProcessorFamily, ProcessorSeries, ProcessorGen);
            }

            if (!DiskCatalog.IsValid(DiskType, DiskCapacity))
            {
                yield return new ValidationResult(
                    "Selecciona un tipo de disco y una capacidad válidos.",
                    new[] { nameof(DiskCapacity) });
            }
            else
            {
                Disk = DiskCatalog.BuildLabel(DiskType, DiskCapacity);
            }

            if (!string.IsNullOrEmpty(RemoteSelection) && RemoteSelection != "new" && RemoteSelection != "keep")
            {
                yield return new ValidationResult(
                    "Selección de acceso remoto inválida.",
                    new[] { nameof(RemoteSelection) });
                yield break;
            }

            if (RemoteSelection != "new")
            {
                yield break;
            }

            if (NewRemoteConnectionType is null)
            {
                yield return new ValidationResult(
                    "Selecciona el tipo de conexión remota.",
                    new[] { nameof(NewRemoteConnectionType) });
                yield break;
            }

            if (NewRemoteConnectionType == RemoteConnectionType.Aplicativo)
            {
                if (string.IsNullOrWhiteSpace(NewRemoteAppDescription))
                {
                    yield return new ValidationResult(
                        "Ingresa el nombre del aplicativo o la URL.",
                        new[] { nameof(NewRemoteAppDescription) });
                }

                yield break;
            }

            // EscritorioRemotoWindows
            if (string.IsNullOrWhiteSpace(NewRemoteIPAddress))
            {
                yield return new ValidationResult("La IP es obligatoria.", new[] { nameof(NewRemoteIPAddress) });
            }
            else if (!RemoteConnectionValidation.IsValidIPv4(NewRemoteIPAddress))
            {
                yield return new ValidationResult("Ingresa una IP válida (ej. 10.0.0.5), con cada octeto entre 0 y 255.", new[] { nameof(NewRemoteIPAddress) });
            }

            if (string.IsNullOrWhiteSpace(NewRemotePort))
            {
                yield return new ValidationResult("El puerto es obligatorio.", new[] { nameof(NewRemotePort) });
            }
            else if (!RemoteConnectionValidation.IsValidPort(NewRemotePort))
            {
                yield return new ValidationResult("El puerto debe ser numérico, entre 1 y 65535.", new[] { nameof(NewRemotePort) });
            }

            if (string.IsNullOrWhiteSpace(NewRemoteUsername))
            {
                yield return new ValidationResult(
                    "El usuario es obligatorio (ej. NOMBREEQUIPO\\usuario).",
                    new[] { nameof(NewRemoteUsername) });
            }

            if (string.IsNullOrWhiteSpace(NewRemotePassword))
            {
                yield return new ValidationResult("La clave es obligatoria.", new[] { nameof(NewRemotePassword) });
            }
        }
    }
}
