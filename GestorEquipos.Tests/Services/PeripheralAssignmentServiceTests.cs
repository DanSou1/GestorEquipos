using Gestor_Equipos.Services.Auth;
using Gestor_Equipos.Services.Implementations;
using Microsoft.EntityFrameworkCore;

namespace GestorEquipos.Tests.Services
{
    public class PeripheralAssignmentServiceTests
    {
        [Fact]
        public async Task AssignAsync_AddsAssignmentRow()
        {
            using var db = TestHelpers.CreateDbContext();
            var peripheral = TestHelpers.CreatePeripheral(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var service = new PeripheralAssignmentService(db, new FakeFileStorageService());

            await service.AssignAsync(peripheral.Id, user.Id);

            var rows = await db.PeripheralAssignments.Where(a => a.PeripheralId == peripheral.Id).ToListAsync();
            Assert.Single(rows);
            Assert.Equal(user.Id, rows[0].UserId);
        }

        [Fact]
        public async Task AssignAsync_ConFoto_PersisteYPermiteRecuperarla()
        {
            using var db = TestHelpers.CreateDbContext();
            var peripheral = TestHelpers.CreatePeripheral(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var service = new PeripheralAssignmentService(db, new FakeFileStorageService());

            await service.AssignAsync(peripheral.Id, user.Id, new FakeFormFile(TestHelpers.CreateTestJpegBytes()));

            var row = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == peripheral.Id);
            Assert.NotNull(row.FotoFileName);

            var foto = await service.GetFotoAsync(row.Id);
            Assert.NotNull(foto);
            Assert.Equal("image/jpeg", foto!.Value.ContentType);
        }

        [Fact]
        public async Task AssignAsync_ConFotoYNovedadConDescripcion_PersisteAmbasYLaDescripcion()
        {
            using var db = TestHelpers.CreateDbContext();
            var peripheral = TestHelpers.CreatePeripheral(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var service = new PeripheralAssignmentService(db, new FakeFileStorageService());

            await service.AssignAsync(
                peripheral.Id, user.Id,
                new FakeFormFile(TestHelpers.CreateTestJpegBytes()),
                new FakeFormFile(TestHelpers.CreateTestJpegBytes()),
                "  Golpe en la carcasa  ");

            var row = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == peripheral.Id);
            Assert.NotNull(row.FotoFileName);
            Assert.NotNull(row.FotoNovedadFileName);
            Assert.Equal("Golpe en la carcasa", row.NovedadDescripcion);

            var fotoNovedad = await service.GetFotoAsync(row.Id, novedad: true);
            Assert.NotNull(fotoNovedad);
        }

        [Fact]
        public async Task AssignAsync_SinFotos_NuncaPersisteCamposDeFoto()
        {
            using var db = TestHelpers.CreateDbContext();
            var peripheral = TestHelpers.CreatePeripheral(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var service = new PeripheralAssignmentService(db, new FakeFileStorageService());

            await service.AssignAsync(peripheral.Id, user.Id);

            var row = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == peripheral.Id);
            Assert.Null(row.FotoFileName);
            Assert.Null(row.FotoNovedadFileName);
            Assert.Null(row.NovedadDescripcion);
        }

        [Fact]
        public async Task AssignAsync_AllowsRaesAssignmentEvenWhenPeripheralRetired()
        {
            using var db = TestHelpers.CreateDbContext();
            var peripheral = TestHelpers.CreatePeripheral(db, estado: false);
            var raesUser = TestHelpers.CreateReservedUser(db, AuthBootstrapper.RaesUserEmail);
            var service = new PeripheralAssignmentService(db, new FakeFileStorageService());

            await service.AssignAsync(peripheral.Id, raesUser.Id, new FakeFormFile(TestHelpers.CreateTestJpegBytes()));

            var row = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == peripheral.Id);
            Assert.Equal(raesUser.Id, row.UserId);
            Assert.NotNull(row.FotoFileName);
        }

        [Fact]
        public async Task GetFotoAsync_SinFoto_RetornaNull()
        {
            using var db = TestHelpers.CreateDbContext();
            var peripheral = TestHelpers.CreatePeripheral(db);
            var user = TestHelpers.CreateUser(db, "Ana");
            var service = new PeripheralAssignmentService(db, new FakeFileStorageService());

            await service.AssignAsync(peripheral.Id, user.Id);
            var row = await db.PeripheralAssignments.SingleAsync(a => a.PeripheralId == peripheral.Id);

            var foto = await service.GetFotoAsync(row.Id);

            Assert.Null(foto);
        }

        [Fact]
        public async Task GetHistoryAsync_ReturnsOrderedDescendingByDate()
        {
            using var db = TestHelpers.CreateDbContext();
            var peripheral = TestHelpers.CreatePeripheral(db);
            var userA = TestHelpers.CreateUser(db, "Ana");
            var userB = TestHelpers.CreateUser(db, "Beto");
            var service = new PeripheralAssignmentService(db, new FakeFileStorageService());

            db.PeripheralAssignments.Add(new GestorEquipos.Models.PeripheralAssignment
            {
                PeripheralId = peripheral.Id,
                UserId = userA.Id,
                DateAsignation = DateOnly.FromDateTime(DateTime.Now.AddDays(-2))
            });
            db.PeripheralAssignments.Add(new GestorEquipos.Models.PeripheralAssignment
            {
                PeripheralId = peripheral.Id,
                UserId = userB.Id,
                DateAsignation = DateOnly.FromDateTime(DateTime.Now.AddDays(-1))
            });
            await db.SaveChangesAsync();

            var history = await service.GetHistoryAsync(peripheral.Id);

            Assert.Equal(userB.Id, history[0].UserId);
            Assert.Equal(userA.Id, history[1].UserId);
        }
    }
}
