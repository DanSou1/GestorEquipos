using Gestor_Equipos.Data;
using Gestor_Equipos.Services;
using GestorEquipos.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace GestorEquipos.Tests
{
    // Fake a mano de IFileStorageService (sin librería de mocking, mismo criterio que el resto
    // del repo) — reutilizado por los tests de CasoTI/Desktop/Peripheral/Asignation/
    // PeripheralAssignment que necesitan simular el guardado de fotos sin tocar disco real.
    public class FakeFileStorageService : IFileStorageService
    {
        public Dictionary<string, byte[]> Saved { get; } = new();
        public bool ThrowOnDelete { get; set; }

        public Task<string> SaveAsync(byte[] content, string fileExtension, CancellationToken ct = default)
        {
            var fileName = $"{Guid.NewGuid():N}{fileExtension}";
            Saved[fileName] = content;
            return Task.FromResult(fileName);
        }

        public Task<byte[]?> ReadAsync(string fileName, CancellationToken ct = default) =>
            Task.FromResult(Saved.TryGetValue(fileName, out var bytes) ? bytes : null);

        public Task<bool> DeleteAsync(string fileName, CancellationToken ct = default)
        {
            if (ThrowOnDelete)
            {
                throw new InvalidOperationException("Storage falló (simulado).");
            }

            return Task.FromResult(Saved.Remove(fileName));
        }
    }

    public class FakeFormFile : IFormFile
    {
        private readonly byte[] _content;

        public FakeFormFile(byte[] content, string fileName = "foto.jpg", string contentType = "image/jpeg")
        {
            _content = content;
            FileName = fileName;
            ContentType = contentType;
        }

        public string ContentType { get; }
        public string ContentDisposition => string.Empty;
        public IHeaderDictionary Headers { get; } = new HeaderDictionary();
        public long Length => _content.Length;
        public string Name => "Foto";
        public string FileName { get; }

        public void CopyTo(Stream target) => target.Write(_content, 0, _content.Length);

        public Task CopyToAsync(Stream target, CancellationToken cancellationToken = default) =>
            target.WriteAsync(_content, 0, _content.Length, cancellationToken);

        public Stream OpenReadStream() => new MemoryStream(_content);
    }

    public static class TestHelpers
    {
        public static byte[] CreateTestJpegBytes(int width = 20, int height = 20)
        {
            using var bitmap = new SkiaSharp.SKBitmap(width, height);
            using var canvas = new SkiaSharp.SKCanvas(bitmap);
            canvas.Clear(SkiaSharp.SKColors.CornflowerBlue);
            using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90);
            return data.ToArray();
        }

        public static MyDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<MyDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
                .Options;
            return new MyDbContext(options);
        }

        public static Desktop CreateDesktop(MyDbContext db, string serialNumber = "SN-0001", bool estado = true)
        {
            var desktopType = new DesktopType { Brand = "Dell", Model = "Optiplex-" + serialNumber };
            var osVersion = new OSVersion { TypeSO = "Windows", Version = "11" };
            var ram = new Ram { Especification = "16GB" };
            db.DesktopTypes.Add(desktopType);
            db.OSVersions.Add(osVersion);
            db.Rams.Add(ram);
            db.SaveChanges();

            var desktop = new Desktop
            {
                NameDesktop = "PC-" + serialNumber,
                SerialNumber = serialNumber,
                Processor = "i5",
                Disk = "512GB SSD",
                DesktopTypeId = desktopType.Id,
                OSVersionId = osVersion.Id,
                RamId = ram.Id,
                RamType = RamType.DDR4,
                Estado = estado
            };
            db.Desktops.Add(desktop);
            db.SaveChanges();
            return desktop;
        }

        public static Users CreateUser(MyDbContext db, string name, bool activo = true, string? email = null)
        {
            var user = new Users
            {
                Name = name,
                LastName = "Apellido",
                Email = email ?? $"{name.ToLowerInvariant()}@empresa.local",
                EmailTeams = email ?? $"{name.ToLowerInvariant()}@empresa.local",
                Activo = activo
            };
            db.Users.Add(user);
            db.SaveChanges();
            return user;
        }

        public static PeripheralType CreatePeripheralType(MyDbContext db, string name = "Monitor")
        {
            var type = new PeripheralType { Name = name };
            db.PeripheralTypes.Add(type);
            db.SaveChanges();
            return type;
        }

        public static Peripheral CreatePeripheral(MyDbContext db, PeripheralType? type = null, int? desktopId = null, bool estado = true)
        {
            type ??= CreatePeripheralType(db);
            var peripheral = new Peripheral
            {
                DesktopId = desktopId,
                PeripheralTypeId = type.Id,
                Brand = "Dell",
                Model = "Test",
                Estado = estado
            };
            db.Peripherals.Add(peripheral);
            db.SaveChanges();
            return peripheral;
        }

        public static Users CreateReservedUser(MyDbContext db, string email)
        {
            var user = new Users
            {
                Name = "Disponible",
                LastName = "Sistema",
                Email = email,
                EmailTeams = email,
                Activo = false
            };
            db.Users.Add(user);
            db.SaveChanges();
            return user;
        }
    }
}
