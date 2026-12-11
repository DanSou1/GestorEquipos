using Gestor_Equipos.Data;
using Gestor_Equipos.Services.Implementations;
using GestorEquipos.Models;
using GestorEquipos.Models.ViewModels.HardwareCapture;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GestorEquipos.Tests.Services
{
    public class HardwareCaptureServiceTests
    {
        private static HardwareCaptureService CreateService(MyDbContext db) =>
            new(db, new DesktopTypeService(db, new PasswordHasher<UserSystem>()));

        private static int SeedUserSystem(MyDbContext db, string username = "tec1")
        {
            var role = db.Rols.FirstOrDefault(r => r.Name == "Técnico en Sistemas") ?? new Rol { Name = "Técnico en Sistemas" };
            if (role.Id == 0)
            {
                db.Rols.Add(role);
                db.SaveChanges();
            }

            var persona = new Users { Name = username, LastName = "Apellido", Email = $"{username}@empresa.local", EmailTeams = $"{username}@empresa.local" };
            db.Users.Add(persona);
            db.SaveChanges();

            var userSystem = new UserSystem { Username = username, UserId = persona.Id, RolId = role.Id, PasswordHash = "x" };
            db.UserSystems.Add(userSystem);
            db.SaveChanges();

            return userSystem.Id;
        }

        private static HardwareCapturePayload BuildPayload(Guid token, Action<HardwareCapturePayload>? customize = null)
        {
            var payload = new HardwareCapturePayload
            {
                Token = token.ToString(),
                NombreEquipo = "pc-contabilidad-07",
                TipoEquipo = "escritorio",
                Marca = "Dell Inc.",
                Modelo = "OptiPlex 7090",
                Serial = "ABCD123",
                Procesador = "Intel(R) Core(TM) i5-10400 CPU @ 2.90GHz",
                MemoriaRamBytes = 17179869184, // 16GB
                MemoriaRamTipoSmbios = 26, // DDR4
                AlmacenamientoTotalGB = 476,
                AlmacenamientoMediaType = "SSD",
                AlmacenamientoBusType = "NVMe",
                SistemaOperativo = "Microsoft Windows 11 Pro",
                TieneBateria = false
            };

            customize?.Invoke(payload);
            return payload;
        }

        [Fact]
        public async Task StartAsync_CreatesSessionWithGeneratedByUserSystemId()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);

            var token = await service.StartAsync(tecId);

            var session = await db.HardwareCaptureSessions.SingleAsync(h => h.Token == token);
            Assert.Equal(tecId, session.GeneratedByUserSystemId);
            Assert.Null(session.CapturedAtUtc);
        }

        [Fact]
        public async Task GetResultAsync_BeforeCapture_ReturnsEsperando()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal(HardwareCaptureStatus.Esperando, result.Status);
        }

        [Fact]
        public async Task GetResultAsync_UnknownToken_ReturnsNoEncontrado()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);

            var result = await service.GetResultAsync(Guid.NewGuid(), tecId);

            Assert.Equal(HardwareCaptureStatus.NoEncontrado, result.Status);
        }

        [Fact]
        public async Task GetResultAsync_TokenBelongsToDifferentTecnico_ReturnsNoEncontrado()
        {
            using var db = TestHelpers.CreateDbContext();
            var tec1Id = SeedUserSystem(db, "tec1");
            var tec2Id = SeedUserSystem(db, "tec2");
            var service = CreateService(db);
            var token = await service.StartAsync(tec1Id);

            var result = await service.GetResultAsync(token, tec2Id);

            Assert.Equal(HardwareCaptureStatus.NoEncontrado, result.Status);
        }

        [Fact]
        public async Task GetResultAsync_AfterExpirationWindow_ReturnsExpirado()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);

            var session = await db.HardwareCaptureSessions.SingleAsync(h => h.Token == token);
            session.CreatedAtUtc = DateTime.UtcNow.AddMinutes(-11);
            await db.SaveChangesAsync();

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal(HardwareCaptureStatus.Expirado, result.Status);
        }

        [Fact]
        public async Task CaptureAsync_UnknownToken_DoesNothingAndDoesNotThrow()
        {
            using var db = TestHelpers.CreateDbContext();
            var service = CreateService(db);

            await service.CaptureAsync(BuildPayload(Guid.NewGuid()));

            Assert.Empty(db.HardwareCaptureSessions.Where(h => h.CapturedAtUtc != null));
        }

        [Fact]
        public async Task CaptureAsync_AlreadyCaptured_IgnoresSecondCapture()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);

            await service.CaptureAsync(BuildPayload(token, p => p.NombreEquipo = "primero"));
            await service.CaptureAsync(BuildPayload(token, p => p.NombreEquipo = "segundo"));

            var session = await db.HardwareCaptureSessions.SingleAsync(h => h.Token == token);
            Assert.Equal("primero", session.DetectedNombreEquipo);
        }

        [Fact]
        public async Task GetResultAsync_AfterCapture_ResolvesProcessorAndDiskMatches()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal(HardwareCaptureStatus.Listo, result.Status);
            Assert.Equal("PC-CONTABILIDAD-07", result.NameDesktop);
            Assert.Equal("Intel", result.ProcessorBrand);
            Assert.Equal("Core", result.ProcessorFamily);
            Assert.Equal("i5", result.ProcessorSeries);
            Assert.Equal("10ma Gen", result.ProcessorGen);
            Assert.Equal("SSD M.2 (NVMe)", result.DiskType);
            Assert.Equal("512GB", result.DiskCapacity);
            Assert.Equal(RamType.DDR4, result.RamType);
            Assert.Equal("ABCD123", result.Serial);
        }

        [Fact]
        public async Task GetResultAsync_MarksConsumedAtUtc_ButCanStillBeRereadWithinWindow()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token));

            var first = await service.GetResultAsync(token, tecId);
            var second = await service.GetResultAsync(token, tecId);

            Assert.Equal(HardwareCaptureStatus.Listo, first.Status);
            Assert.Equal(HardwareCaptureStatus.Listo, second.Status);

            var session = await db.HardwareCaptureSessions.SingleAsync(h => h.Token == token);
            Assert.NotNull(session.ConsumedAtUtc);
        }

        [Theory]
        [InlineData(20, RamType.DDR2)]
        [InlineData(21, RamType.DDR2)]
        [InlineData(24, RamType.DDR3)]
        [InlineData(26, RamType.DDR4)]
        [InlineData(29, RamType.DDR3)] // LPDDR3
        [InlineData(30, RamType.DDR4)] // LPDDR4 / LPDDR4X
        [InlineData(34, RamType.DDR5)]
        [InlineData(35, RamType.DDR5)] // LPDDR5 / LPDDR5X — confirmado con hardware real (laptop con RAM soldada)
        public async Task GetResultAsync_MapsSmbiosMemoryTypeIncludingLpddrVariants(int smbiosCode, RamType expected)
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p => p.MemoriaRamTipoSmbios = smbiosCode));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal(expected, result.RamType);
        }

        [Fact]
        public async Task GetResultAsync_UnrecognizedSmbiosMemoryType_LeavesRamTypeUnmatched()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p => p.MemoriaRamTipoSmbios = 2)); // "Unknown"

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.RamType);
        }

        [Fact]
        public async Task GetResultAsync_MatchesDesktopTypeByBrandWhenOnlyOneCatalogRowForThatBrand()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var desktopType = new DesktopType { Brand = "Dell", Model = "OptiPlex 7090" };
            db.DesktopTypes.Add(desktopType);
            await db.SaveChangesAsync();

            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal(desktopType.Id, result.DesktopTypeId);
            Assert.Equal("Dell", result.DesktopTypeBrand);
        }

        [Fact]
        public async Task GetResultAsync_DoesNotAutoSelectSingleBrandRow_WhenModelDoesNotMatch()
        {
            // Regresión: un Lenovo 82X7 real quedó matcheado contra una fila Lenovo existente que
            // no tenía nada que ver ("ThinkCentre M920q-TEST"), solo porque era la única fila de
            // esa Marca en el catálogo — el Modelo nunca se comparaba en ese camino. No debe
            // volver a pasar: sin coincidencia real de Modelo, no hay match, y en su lugar debe
            // ofrecerse la sugerencia de alta.
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            db.DesktopTypes.Add(new DesktopType { Brand = "Lenovo", Model = "ThinkCentre M920q-TEST" });
            await db.SaveChangesAsync();

            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p =>
            {
                p.Marca = "LENOVO";
                p.Modelo = "82X7";
            }));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.DesktopTypeId);
            Assert.Null(result.DesktopTypeBrand);
            Assert.Equal("Lenovo", result.SuggestedDesktopTypeBrand);
            Assert.Equal("82X7", result.SuggestedDesktopTypeModel);
        }

        [Fact]
        public async Task GetResultAsync_LeavesDesktopTypeUnmatched_WhenBrandAmbiguousAndModelDoesNotNarrowIt()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            db.DesktopTypes.Add(new DesktopType { Brand = "Dell", Model = "Latitude 5420" });
            db.DesktopTypes.Add(new DesktopType { Brand = "Dell", Model = "Vostro 3500" });
            await db.SaveChangesAsync();

            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p => p.Modelo = "ABC12345XYZ"));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.DesktopTypeId);
        }

        [Fact]
        public async Task GetResultAsync_MatchesOSVersionByDisplayString()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var osVersion = new OSVersion { TypeSO = "Windows", Version = "11 Pro" };
            db.OSVersions.Add(osVersion);
            await db.SaveChangesAsync();

            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal(osVersion.Id, result.OSVersionId);
        }

        [Fact]
        public async Task GetResultAsync_MatchesRamByExactDetectedGb()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var ram = new Ram { Especification = "16GB" };
            db.Rams.Add(ram);
            await db.SaveChangesAsync();

            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token)); // 17179869184 bytes = 16GB

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal(ram.Id, result.RamId);
        }

        [Fact]
        public async Task GetResultAsync_LeavesRamUnmatched_WhenNoCatalogRowHasThatExactGb()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            db.Rams.Add(new Ram { Especification = "8GB" });
            await db.SaveChangesAsync();

            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token)); // 16GB detectado, catálogo solo tiene 8GB

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.RamId);
        }

        [Fact]
        public async Task GetResultAsync_NoDesktopTypeMatch_SuggestsNormalizedBrandAndModel()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token)); // Marca "Dell Inc.", Modelo "OptiPlex 7090", sin fila en catálogo

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.DesktopTypeId);
            Assert.Equal("Dell", result.SuggestedDesktopTypeBrand);
            Assert.Equal("OptiPlex 7090", result.SuggestedDesktopTypeModel);
        }

        [Fact]
        public async Task GetResultAsync_UnrecognizedManufacturer_DoesNotSuggestQuickAdd()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p => p.Marca = "Framework Computer Inc."));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.SuggestedDesktopTypeBrand);
            Assert.Null(result.SuggestedDesktopTypeModel);
        }

        [Fact]
        public async Task GetResultAsync_PlaceholderModel_DoesNotSuggestQuickAdd()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p => p.Modelo = "System Product Name"));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.SuggestedDesktopTypeBrand);
            Assert.Null(result.SuggestedDesktopTypeModel);
        }

        [Fact]
        public async Task CreateDesktopTypeFromCaptureAsync_CreatesNormalizedEntry_AndReturnsItsId()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token));

            var result = await service.CreateDesktopTypeFromCaptureAsync(token, tecId);

            Assert.Equal("Dell", result.Brand);
            Assert.Equal("OptiPlex 7090", result.Model);
            var created = await db.DesktopTypes.SingleAsync(t => t.Id == result.DesktopTypeId);
            Assert.Equal("Dell", created.Brand);
            Assert.Equal("OptiPlex 7090", created.Model);
        }

        [Fact]
        public async Task CreateDesktopTypeFromCaptureAsync_EntryAlreadyExists_ReturnsExistingIdWithoutDuplicating()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var existing = new DesktopType { Brand = "Dell", Model = "OptiPlex 7090" };
            db.DesktopTypes.Add(existing);
            await db.SaveChangesAsync();

            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token));

            var result = await service.CreateDesktopTypeFromCaptureAsync(token, tecId);

            Assert.Equal(existing.Id, result.DesktopTypeId);
            Assert.Single(db.DesktopTypes.Where(t => t.Brand == "Dell" && t.Model == "OptiPlex 7090"));
        }

        [Fact]
        public async Task CreateDesktopTypeFromCaptureAsync_TokenBelongsToDifferentTecnico_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var tec1Id = SeedUserSystem(db, "tec1");
            var tec2Id = SeedUserSystem(db, "tec2");
            var service = CreateService(db);
            var token = await service.StartAsync(tec1Id);
            await service.CaptureAsync(BuildPayload(token));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CreateDesktopTypeFromCaptureAsync(token, tec2Id));
        }

        [Fact]
        public async Task CreateDesktopTypeFromCaptureAsync_UnrecognizedManufacturer_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p => p.Marca = "Framework Computer Inc."));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CreateDesktopTypeFromCaptureAsync(token, tecId));
        }

        [Fact]
        public async Task GetResultAsync_StaticIp_FillsRemoteIPAddress()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p =>
            {
                p.DireccionIPv4 = "10.0.5.23";
                p.IpEsEstatica = true;
            }));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Equal("10.0.5.23", result.RemoteIPAddress);
        }

        [Fact]
        public async Task GetResultAsync_DhcpIp_DoesNotFillRemoteIPAddress()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p =>
            {
                p.DireccionIPv4 = "192.168.1.150";
                p.IpEsEstatica = false;
            }));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.RemoteIPAddress);
        }

        [Fact]
        public async Task GetResultAsync_MalformedDetectedIp_DoesNotFillRemoteIPAddress()
        {
            using var db = TestHelpers.CreateDbContext();
            var tecId = SeedUserSystem(db);
            var service = CreateService(db);
            var token = await service.StartAsync(tecId);
            await service.CaptureAsync(BuildPayload(token, p =>
            {
                p.DireccionIPv4 = "not-an-ip";
                p.IpEsEstatica = true;
            }));

            var result = await service.GetResultAsync(token, tecId);

            Assert.Null(result.RemoteIPAddress);
        }
    }
}
