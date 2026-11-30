using Gestor_Equipos.Services.Auth;
using Gestor_Equipos.Services.Implementations;
using GestorEquipos.Models.ViewModels.Peripheral;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GestorEquipos.Tests.Services
{
    public class PeripheralServiceTests
    {
        private static PeripheralService BuildService(
            Gestor_Equipos.Data.MyDbContext db,
            out PeripheralAssignmentService assignmentService)
        {
            assignmentService = new PeripheralAssignmentService(db, new FakeFileStorageService());
            return new PeripheralService(
                db, new PasswordHasher<GestorEquipos.Models.UserSystem>(),
                assignmentService, new PeripheralMaintenanceService(db),
                new FakeFileStorageService());
        }

        private static PeripheralCreateViewModel BuildCreateViewModel(int desktopId, int peripheralTypeId)
        {
            return new PeripheralCreateViewModel
            {
                DesktopId = desktopId,
                PeripheralTypeId = peripheralTypeId,
                Brand = "Dell",
                Model = "Test"
            };
        }

        [Fact]
        public async Task AddAsync_SinFotos_NuncaPersisteCamposDeFoto()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            var service = BuildService(db, out _);

            var id = await service.AddAsync(BuildCreateViewModel(desktop.Id, type.Id));

            var peripheral = await db.Peripherals.SingleAsync(p => p.Id == id);
            Assert.Null(peripheral.FotoFileName);
            Assert.Null(peripheral.FotoNovedadFileName);
        }

        [Fact]
        public async Task AddAsync_ConFoto_PersisteYPermiteRecuperarla()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            var service = BuildService(db, out _);
            var vm = BuildCreateViewModel(desktop.Id, type.Id);
            vm.Foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());

            var id = await service.AddAsync(vm);

            var peripheral = await db.Peripherals.SingleAsync(p => p.Id == id);
            Assert.NotNull(peripheral.FotoFileName);

            var foto = await service.GetFotoAsync(id);
            Assert.NotNull(foto);
            Assert.Equal("image/jpeg", foto!.Value.ContentType);
        }

        [Fact]
        public async Task AddAsync_ConFotoYNovedadConDescripcion_PersisteAmbasYLaDescripcion()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            var service = BuildService(db, out _);
            var vm = BuildCreateViewModel(desktop.Id, type.Id);
            vm.Foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());
            vm.FotoNovedad = new FakeFormFile(TestHelpers.CreateTestJpegBytes());
            vm.NovedadDescripcion = "  Golpe en la carcasa  ";

            var id = await service.AddAsync(vm);

            var peripheral = await db.Peripherals.SingleAsync(p => p.Id == id);
            Assert.NotNull(peripheral.FotoFileName);
            Assert.NotNull(peripheral.FotoNovedadFileName);
            Assert.Equal("Golpe en la carcasa", peripheral.NovedadDescripcion);

            var fotoNovedad = await service.GetFotoAsync(id, novedad: true);
            Assert.NotNull(fotoNovedad);
        }

        [Fact]
        public async Task AddAsync_AutoAsignacionAlTitularDelDesktop_NuncaPersisteFotos()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var service = BuildService(db, out _);

            db.Asignations.Add(new GestorEquipos.Models.Asignation
            {
                DesktopId = desktop.Id,
                UserId = user.Id,
                DateAsignation = DateOnly.FromDateTime(DateTime.Now)
            });
            await db.SaveChangesAsync();

            var vm = BuildCreateViewModel(desktop.Id, type.Id);
            vm.Foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());

            var id = await service.AddAsync(vm);

            var autoAssignment = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == id);
            Assert.Equal(user.Id, autoAssignment.UserId);
            Assert.Null(autoAssignment.FotoFileName);

            var peripheral = await db.Peripherals.SingleAsync(p => p.Id == id);
            Assert.NotNull(peripheral.FotoFileName);
        }

        [Fact]
        public async Task RetireToRaesAsync_SinFoto_NuncaPersisteCamposDeFotoEnLaAsignacionDeRaes()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            TestHelpers.CreateReservedUser(db, AuthBootstrapper.RaesUserEmail);
            var service = BuildService(db, out _);
            var id = await service.AddAsync(BuildCreateViewModel(desktop.Id, type.Id));

            await service.RetireToRaesAsync(id);

            var peripheral = await db.Peripherals.SingleAsync(p => p.Id == id);
            Assert.False(peripheral.Estado);
            var raesRow = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == id);
            Assert.Null(raesRow.FotoFileName);
        }

        [Fact]
        public async Task RetireToRaesAsync_ConFoto_PersisteLaFotoEnLaAsignacionDeRaes()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            TestHelpers.CreateReservedUser(db, AuthBootstrapper.RaesUserEmail);
            var service = BuildService(db, out var assignmentService);
            var id = await service.AddAsync(BuildCreateViewModel(desktop.Id, type.Id));

            await service.RetireToRaesAsync(id, new FakeFormFile(TestHelpers.CreateTestJpegBytes()));

            var raesRow = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == id);
            Assert.NotNull(raesRow.FotoFileName);

            var foto = await assignmentService.GetFotoAsync(raesRow.Id);
            Assert.NotNull(foto);
        }

        [Fact]
        public async Task GetFotoAsync_SinFoto_RetornaNull()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            var service = BuildService(db, out _);
            var id = await service.AddAsync(BuildCreateViewModel(desktop.Id, type.Id));

            var foto = await service.GetFotoAsync(id);

            Assert.Null(foto);
        }

        [Fact]
        public async Task GetDetailAsync_ExponeTieneFotoYHistorialConFotos()
        {
            using var db = TestHelpers.CreateDbContext();
            var desktop = TestHelpers.CreateDesktop(db);
            var type = TestHelpers.CreatePeripheralType(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var service = BuildService(db, out var assignmentService);
            var vm = BuildCreateViewModel(desktop.Id, type.Id);
            vm.Foto = new FakeFormFile(TestHelpers.CreateTestJpegBytes());
            var id = await service.AddAsync(vm);

            await assignmentService.AssignAsync(id, user.Id, new FakeFormFile(TestHelpers.CreateTestJpegBytes()));

            var detail = await service.GetDetailAsync(id);

            Assert.NotNull(detail);
            Assert.True(detail!.TieneFoto);
            Assert.False(detail.TieneFotoNovedad);
            var historyItem = Assert.Single(detail.AssignmentHistory);
            Assert.True(historyItem.TieneFoto);
        }
    }
}
