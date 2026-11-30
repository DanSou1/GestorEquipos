using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Gestor_Equipos.Services.Implementations
{
    // Guarda los archivos fuera de wwwroot (para que nunca los sirva UseStaticFiles sin
    // autenticación) en una carpeta configurable, compartida entre todas las entidades que
    // adjuntan fotos (CasoTI, Desktop, Peripheral, Asignation, PeripheralAssignment): ruta
    // absoluta en Docker (/app/App_Data/fotos, mapeada a un volumen — ver docker-compose.yml)
    // o relativa a ContentRootPath en desarrollo local.
    public class LocalFileStorageService : IFileStorageService
    {
        private readonly string _basePath;

        public LocalFileStorageService(IConfiguration configuration, IHostEnvironment env)
        {
            var configuredPath = configuration["Fotos:BasePath"] ?? "App_Data/fotos";
            _basePath = Path.IsPathRooted(configuredPath)
                ? configuredPath
                : Path.Combine(env.ContentRootPath, configuredPath);

            Directory.CreateDirectory(_basePath);
        }

        public async Task<string> SaveAsync(byte[] content, string fileExtension, CancellationToken ct = default)
        {
            var fileName = $"{Guid.NewGuid():N}{fileExtension}";
            var path = ResolvePath(fileName);
            await File.WriteAllBytesAsync(path, content, ct);
            return fileName;
        }

        public async Task<byte[]?> ReadAsync(string fileName, CancellationToken ct = default)
        {
            var path = ResolvePath(fileName);
            if (!File.Exists(path))
            {
                return null;
            }

            return await File.ReadAllBytesAsync(path, ct);
        }

        public Task<bool> DeleteAsync(string fileName, CancellationToken ct = default)
        {
            var path = ResolvePath(fileName);
            if (!File.Exists(path))
            {
                return Task.FromResult(false);
            }

            File.Delete(path);
            return Task.FromResult(true);
        }

        // Defensa contra path traversal: aunque hoy fileName siempre viene de SaveAsync/la BD
        // (nunca directamente del cliente), se verifica que la ruta resuelta siga bajo
        // _basePath antes de tocar el disco.
        private string ResolvePath(string fileName)
        {
            var fullPath = Path.GetFullPath(Path.Combine(_basePath, fileName));
            var fullBasePath = Path.GetFullPath(_basePath);
            if (!fullPath.StartsWith(fullBasePath, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Nombre de archivo inválido.");
            }

            return fullPath;
        }
    }
}
