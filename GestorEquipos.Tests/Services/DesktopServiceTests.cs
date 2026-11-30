using Gestor_Equipos.Services.Auth;
using Gestor_Equipos.Services.Implementations;
using GestorEquipos.Models.ViewModels.Desktop;
using Microsoft.EntityFrameworkCore;

namespace GestorEquipos.Tests.Services
{
    public class DesktopServiceTests
    {
        private static DesktopCreateViewModel BuildCreateViewModel(
            GestorEquipos.Models.DesktopType desktopType, GestorEquipos.Models.OSVersion osVersion, GestorEquipos.Models.Ram ram,
            string serialNumber = "SN-1000")
        {
            return new DesktopCreateViewModel
            {
                NameDesktop = "PC-" + serialNumber,
                SerialNumber = serialNumber,
                Processor = "i5",
                Disk = "512GB SSD",
                DesktopTypeId = desktopType.Id,
                OSVersionId = osVersion.Id,
                RamId = ram.Id,
                RamType = GestorEquipos.Models.RamType.DDR4
            };
        }

        private static (GestorEquipos.Models.DesktopType DesktopType, GestorEquipos.Models.OSVersion OSVersion, GestorEquipos.Models.Ram Ram) SeedCatalogs(Gestor_Equipos.Data.MyDbContext db)
        {
            var desktopType = new GestorEquipos.Models.DesktopType { Brand = "Dell", Model = "Optiplex" };
            var osVersion = new GestorEquipos.Models.OSVersion { TypeSO = "Windows", Version = "11" };
            var ram = new GestorEquipos.Models.Ram { Especification = "16GB" };
            db.DesktopTypes.Add(desktopType);
            db.OSVersions.Add(osVersion);
            db.Rams.Add(ram);
            db.SaveChanges();
            return (desktopType, osVersion, ram);
        }

        [Fact]
        public async Task CreateAsync_SinFotos_NuncaPersisteCamposDeFoto()
        {
            using var db = TestHelpers.CreateDbContext();
            var (desktopType, osVersion, ram) = SeedCatalogs(db);
            var service = new DesktopService(db, new AsignationService(db, new FakeFileStorageService()), new FakeFileStorageService());

            var id = await service.CreateAsync(BuildCreateViewModel(desktopType, osVersion, ram));

            var desktop = await db.Desktops.SingleAsync(d => d.Id == id);
            Assert.Null(desktop.FotoFileName);
            Assert.Null(desktop.FotoNovedadFileName);
            Assert.Null(desktop.NovedadDescripcion);
        }

        [Fact]
        public async Task CreateAsync_ConFoto_PersisteYPermiteRecuperarla()
        {
            using var db = TestHelpers.CreateDbContext();
            var (desktopType, osVersion, ram) = SeedCatalogs(db);
            var service = new DesktopService(db, new AsignationService(db, new FakeFileStorageService()), new FakeFileStorageService());
            var vm = BuildCreateViewModel(desktopType, osVersion, ram);
            vm.Foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());

            var id = await service.CreateAsync(vm);

            var desktop = await db.Desktops.SingleAsync(d => d.Id == id);
            Assert.NotNull(desktop.FotoFileName);

            var foto = await service.GetFotoAsync(id);
            Assert.NotNull(foto);
            Assert.Equal("image/jpeg", foto!.Value.ContentType);
        }

        [Fact]
        public async Task CreateAsync_ConFotoYNovedadConDescripcion_PersisteAmbasYLaDescripcion()
        {
            using var db = TestHelpers.CreateDbContext();
            var (desktopType, osVersion, ram) = SeedCatalogs(db);
            var service = new DesktopService(db, new AsignationService(db, new FakeFileStorageService()), new FakeFileStorageService());
            var vm = BuildCreateViewModel(desktopType, osVersion, ram);
            vm.Foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());
            vm.FotoNovedad = new FakeFormFile(TestHelpers.CreateTestJpegBytes());
            vm.NovedadDescripcion = "  Golpe en la carcasa  ";

            var id = await service.CreateAsync(vm);

            var desktop = await db.Desktops.SingleAsync(d => d.Id == id);
            Assert.NotNull(desktop.FotoFileName);
            Assert.NotNull(desktop.FotoNovedadFileName);
            Assert.Equal("Golpe en la carcasa", desktop.NovedadDescripcion);

            var fotoNovedad = await service.GetFotoAsync(id, novedad: true);
            Assert.NotNull(fotoNovedad);
        }

        [Fact]
        public async Task DeactivateAsync_SinFoto_NuncaPersisteCamposDeFotoEnLaAsignacionDeRaes()
        {
            using var db = TestHelpers.CreateDbContext();
            var (desktopType, osVersion, ram) = SeedCatalogs(db);
            TestHelpers.CreateReservedUser(db, AuthBootstrapper.RaesUserEmail);
            var service = new DesktopService(db, new AsignationService(db, new FakeFileStorageService()), new FakeFileStorageService());
            var id = await service.CreateAsync(BuildCreateViewModel(desktopType, osVersion, ram));

            await service.DeactivateAsync(id);

            var desktop = await db.Desktops.SingleAsync(d => d.Id == id);
            Assert.False(desktop.Estado);
            var raesRow = await db.Asignations.SingleAsync(a => a.DesktopId == id);
            Assert.Null(raesRow.FotoFileName);
        }

        [Fact]
        public async Task DeactivateAsync_ConFoto_PersisteLaFotoEnLaAsignacionDeRaes()
        {
            using var db = TestHelpers.CreateDbContext();
            var (desktopType, osVersion, ram) = SeedCatalogs(db);
            TestHelpers.CreateReservedUser(db, AuthBootstrapper.RaesUserEmail);
            var asignationService = new AsignationService(db, new FakeFileStorageService());
            var service = new DesktopService(db, asignationService, new FakeFileStorageService());
            var id = await service.CreateAsync(BuildCreateViewModel(desktopType, osVersion, ram));

            await service.DeactivateAsync(id, new FakeFormFile(TestHelpers.CreateTestJpegBytes()));

            var raesRow = await db.Asignations.SingleAsync(a => a.DesktopId == id);
            Assert.NotNull(raesRow.FotoFileName);

            var foto = await asignationService.GetFotoAsync(raesRow.Id);
            Assert.NotNull(foto);
        }

        [Fact]
        public async Task GetFotoAsync_SinFoto_RetornaNull()
        {
            using var db = TestHelpers.CreateDbContext();
            var (desktopType, osVersion, ram) = SeedCatalogs(db);
            var service = new DesktopService(db, new AsignationService(db, new FakeFileStorageService()), new FakeFileStorageService());
            var id = await service.CreateAsync(BuildCreateViewModel(desktopType, osVersion, ram));

            var foto = await service.GetFotoAsync(id);

            Assert.Null(foto);
        }

        [Fact]
        public async Task GetDetailAsync_ExponeTieneFotoYHistorialConFotos()
        {
            using var db = TestHelpers.CreateDbContext();
            var (desktopType, osVersion, ram) = SeedCatalogs(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var asignationService = new AsignationService(db, new FakeFileStorageService());
            var service = new DesktopService(db, asignationService, new FakeFileStorageService());
            var vm = BuildCreateViewModel(desktopType, osVersion, ram);
            vm.Foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());
            var id = await service.CreateAsync(vm);

            await asignationService.AssignAsync(id, user.Id, new FakeFormFile(TestHelpers.CreateTestJpegBytes()));

            var detail = await service.GetDetailAsync(id);

            Assert.NotNull(detail);
            Assert.True(detail!.TieneFoto);
            Assert.False(detail.TieneFotoNovedad);
            var historyItem = Assert.Single(detail.AsignationHistory);
            Assert.True(historyItem.TieneFoto);
        }
    }
}
