using Microsoft.AspNetCore.Http;

namespace Gestor_Equipos.Services.Implementations
{
    // Lógica compartida de "procesar hasta 2 fotos (normal + novedad) + una descripción corta
    // de la novedad" — usada por CreateAsync/AssignAsync de Desktop/Peripheral/Asignation/
    // PeripheralAssignment, para no repetir el mismo bloque 4 veces. CasoTIService no la usa
    // (sigue con su lógica inline de una sola foto, para minimizar el diff sobre código ya
    // probado).
    public static class EntityPhotoUploadHelper
    {
        public sealed record Result(
            string? FotoFileName,
            string? FotoContentType,
            string? FotoNovedadFileName,
            string? FotoNovedadContentType,
            string? NovedadDescripcion);

        public static async Task<Result> ProcessAsync(
            IFileStorageService fileStorageService,
            IFormFile? foto,
            IFormFile? fotoNovedad,
            string? novedadDescripcion,
            CancellationToken ct = default)
        {
            var (fotoFileName, fotoContentType) = await SaveOneAsync(fileStorageService, foto, ct);
            var (novedadFileName, novedadContentType) = await SaveOneAsync(fileStorageService, fotoNovedad, ct);

            var descripcion = string.IsNullOrWhiteSpace(novedadDescripcion) ? null : novedadDescripcion.Trim();

            return new Result(fotoFileName, fotoContentType, novedadFileName, novedadContentType, descripcion);
        }

        private static async Task<(string? FileName, string? ContentType)> SaveOneAsync(
            IFileStorageService fileStorageService, IFormFile? file, CancellationToken ct)
        {
            if (file is null || file.Length == 0)
            {
                return (null, null);
            }

            if (file.Length > PhotoProcessor.MaxUploadBytes)
            {
                throw new InvalidOperationException("La foto no debe superar los 8 MB.");
            }

            using var memoryStream = new MemoryStream();
            await file.CopyToAsync(memoryStream, ct);
            var (processedBytes, contentType) = PhotoProcessor.Process(memoryStream.ToArray());

            var fileName = await fileStorageService.SaveAsync(processedBytes, ".jpg", ct);
            return (fileName, contentType);
        }
    }
}
