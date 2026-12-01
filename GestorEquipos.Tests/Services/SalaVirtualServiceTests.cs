using Gestor_Equipos.Data;
using Gestor_Equipos.Services.Auth;
using Gestor_Equipos.Services.Implementations;
using GestorEquipos.Models;
using GestorEquipos.Models.ViewModels.SalaVirtual;
using GestorEquipos.Tests.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class SalaVirtualServiceTests
    {
        private const string AccountA = "a@empresa.local";
        private const string AccountB = "b@empresa.local";

        private static IConfiguration CreateConfig(params string[] accounts)
        {
            var dict = new Dictionary<string, string?>();
            for (var i = 0; i < accounts.Length; i++)
            {
                dict[$"Zoom:Accounts:{i}"] = accounts[i];
            }

            return new ConfigurationBuilder().AddInMemoryCollection(dict).Build();
        }

        private static SalaVirtualService CreateService(MyDbContext db, FakeZoomMeetingClient? zoomClient = null, IConfiguration? configuration = null) =>
            new(db, zoomClient ?? new FakeZoomMeetingClient(), configuration ?? CreateConfig(AccountA, AccountB), NullLogger<SalaVirtualService>.Instance);

        private static Users SeedPersona(MyDbContext db, string name = "Persona1")
        {
            var persona = new Users
            {
                Name = name,
                LastName = "Apellido",
                Email = $"{name.ToLowerInvariant()}@empresa.local",
                EmailTeams = $"{name.ToLowerInvariant()}@empresa.local"
            };
            db.Users.Add(persona);
            db.SaveChanges();
            return persona;
        }

        private static DateTime FutureSlot(int daysAhead = 1, int hour = 10) =>
            DateTime.Now.Date.AddDays(daysAhead).AddHours(hour);

        private static SalaVirtualReservarViewModel NewVm(DateTime inicio, int duration = 60, bool grabar = false, string asunto = "Reunión de prueba") => new()
        {
            Asunto = asunto,
            FechaHoraInicio = inicio,
            DurationMinutes = duration,
            Grabar = grabar
        };

        [Fact]
        public async Task ReservarAsync_FreeSlot_AssignsFirstAccountAndCreatesReserva()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);

            var id = await service.ReservarAsync(NewVm(FutureSlot()), persona.Id);

            var reserva = await db.SalaVirtualReservas.SingleAsync(r => r.Id == id);
            Assert.Equal(AccountA, reserva.ZoomAccountEmail);
            Assert.Equal(SalaVirtualReservaEstado.Programada, reserva.Estado);
            Assert.NotEmpty(reserva.ZoomJoinUrl);
        }

        [Fact]
        public async Task ReservarAsync_FirstAccountBusyInDb_AssignsSecondAccount()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var slot = FutureSlot();

            await service.ReservarAsync(NewVm(slot), persona.Id);
            var secondId = await service.ReservarAsync(NewVm(slot), persona.Id);

            var segunda = await db.SalaVirtualReservas.SingleAsync(r => r.Id == secondId);
            Assert.Equal(AccountB, segunda.ZoomAccountEmail);
        }

        [Fact]
        public async Task ReservarAsync_BothAccountsBusyInDb_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var slot = FutureSlot();

            await service.ReservarAsync(NewVm(slot), persona.Id);
            await service.ReservarAsync(NewVm(slot), persona.Id);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.ReservarAsync(NewVm(slot), persona.Id));
        }

        [Fact]
        public async Task ReservarAsync_AccountBusyLiveOnZoomOnly_SkipsToOtherAccount()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var slot = FutureSlot();
            var zoomClient = new FakeZoomMeetingClient();
            zoomClient.ExternalMeetings[AccountA] = new() { (9001L, "Externa", slot, slot.AddHours(1)) };
            var service = CreateService(db, zoomClient);

            var id = await service.ReservarAsync(NewVm(slot), persona.Id);

            var reserva = await db.SalaVirtualReservas.SingleAsync(r => r.Id == id);
            Assert.Equal(AccountB, reserva.ZoomAccountEmail);
        }

        [Fact]
        public async Task ReservarAsync_PastDateTime_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ReservarAsync(NewVm(DateTime.Now.AddHours(-1)), persona.Id));
        }

        [Fact]
        public async Task ReservarAsync_EmptyAsunto_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ReservarAsync(NewVm(FutureSlot(), asunto: "   "), persona.Id));
        }

        [Fact]
        public async Task ReservarAsync_DurationOutOfRange_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ReservarAsync(NewVm(FutureSlot(), duration: 0), persona.Id));
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ReservarAsync(NewVm(FutureSlot(), duration: 481), persona.Id));
        }

        [Fact]
        public async Task ReservarAsync_GrabarTrue_PassesCloudRecordingToZoomClient()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);

            await service.ReservarAsync(NewVm(FutureSlot(), grabar: true), persona.Id);

            Assert.True(zoomClient.CreateCalls.Single().RecordToCloud);
        }

        [Fact]
        public async Task CancelarAsync_Owner_CancelsAndCallsZoomDelete()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var id = await service.ReservarAsync(NewVm(FutureSlot()), persona.Id);
            var reserva = await db.SalaVirtualReservas.SingleAsync(r => r.Id == id);

            await service.CancelarAsync(id, persona.Id);

            Assert.Equal(SalaVirtualReservaEstado.Cancelada, (await db.SalaVirtualReservas.SingleAsync(r => r.Id == id)).Estado);
            Assert.True(zoomClient.Created[reserva.ZoomMeetingId].Deleted);
        }

        [Fact]
        public async Task CancelarAsync_NotOwner_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db, "Persona1");
            var otraPersona = SeedPersona(db, "Persona2");
            var service = CreateService(db);
            var id = await service.ReservarAsync(NewVm(FutureSlot()), persona.Id);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CancelarAsync(id, otraPersona.Id));
        }

        [Fact]
        public async Task CancelarAsync_ZoomDeleteThrows_StillCancelsLocally()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var id = await service.ReservarAsync(NewVm(FutureSlot()), persona.Id);
            zoomClient.ThrowOnDelete = true;

            await service.CancelarAsync(id, persona.Id);

            Assert.Equal(SalaVirtualReservaEstado.Cancelada, (await db.SalaVirtualReservas.SingleAsync(r => r.Id == id)).Estado);
        }

        [Fact]
        public async Task GetDisponibilidadAsync_MarksReservaCanceladaWhenZoomMeetingNoLongerExists()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var id = await service.ReservarAsync(NewVm(FutureSlot()), persona.Id);
            var reserva = await db.SalaVirtualReservas.SingleAsync(r => r.Id == id);
            zoomClient.Created[reserva.ZoomMeetingId] = zoomClient.Created[reserva.ZoomMeetingId] with { Deleted = true };

            await service.GetDisponibilidadAsync(persona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.Equal(SalaVirtualReservaEstado.Cancelada, (await db.SalaVirtualReservas.SingleAsync(r => r.Id == id)).Estado);
        }

        [Fact]
        public async Task GetEventosAsync_IncludesLocalReservaWithCreadorName()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db, "Ana");
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var slot = FutureSlot();
            await service.ReservarAsync(NewVm(slot, asunto: "Reunión de Ana"), persona.Id);

            var eventos = await service.GetEventosAsync(slot.AddHours(-1), slot.AddHours(2));

            var evento = Assert.Single(eventos);
            Assert.Equal("Reunión de Ana", evento.Asunto);
            Assert.Equal("Ana Apellido", evento.Creador);
            Assert.Equal(slot, evento.Inicio);
        }

        [Fact]
        public async Task GetEventosAsync_IncludesExternalZoomMeetingNotInLocalDb()
        {
            using var db = TestHelpers.CreateDbContext();
            var zoomClient = new FakeZoomMeetingClient();
            var slot = FutureSlot();
            zoomClient.ExternalMeetings[AccountA] = new() { (5001L, "Comité externo", slot, slot.AddHours(1)) };
            var service = CreateService(db, zoomClient);

            var eventos = await service.GetEventosAsync(slot.AddHours(-1), slot.AddHours(2));

            var evento = Assert.Single(eventos);
            Assert.Equal("Comité externo", evento.Asunto);
            Assert.Contains(AccountA, evento.Creador);
        }

        [Fact]
        public async Task GetEventosAsync_ExcludesLiveZoomMeetingThatMatchesALocalReserva()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var slot = FutureSlot();
            await service.ReservarAsync(NewVm(slot), persona.Id);

            var eventos = await service.GetEventosAsync(slot.AddHours(-1), slot.AddHours(2));

            Assert.Single(eventos);
        }

        [Fact]
        public async Task GetEventosAsync_FiltersOutEventsOutsideRequestedRange()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var zoomClient = new FakeZoomMeetingClient();
            var service = CreateService(db, zoomClient);
            var slot = FutureSlot(daysAhead: 10);
            await service.ReservarAsync(NewVm(slot), persona.Id);

            var eventos = await service.GetEventosAsync(FutureSlot(daysAhead: 1), FutureSlot(daysAhead: 2));

            Assert.Empty(eventos);
        }

        [Fact]
        public async Task GetDisponibilidadAsync_Colaborador_SeesOwnReservas_AuditorDoesNot()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersona(db);
            var service = CreateService(db);
            await service.ReservarAsync(NewVm(FutureSlot()), persona.Id);

            var agendaColaborador = await service.GetDisponibilidadAsync(persona.Id, AuthBootstrapper.ColaboradorRoleName);
            Assert.Single(agendaColaborador.MisReservas);
            Assert.True(agendaColaborador.PuedeReservar);

            var agendaAuditor = await service.GetDisponibilidadAsync(persona.Id, AuthBootstrapper.AuditorRoleName);
            Assert.Empty(agendaAuditor.MisReservas);
            Assert.False(agendaAuditor.PuedeReservar);
        }
    }
}
