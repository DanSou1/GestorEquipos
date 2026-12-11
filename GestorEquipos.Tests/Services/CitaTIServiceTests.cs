using Gestor_Equipos.Data;
using Gestor_Equipos.Services.Auth;
using Gestor_Equipos.Services.Implementations;
using GestorEquipos.Models;
using GestorEquipos.Tests.TestDoubles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace GestorEquipos.Tests.Services
{
    public class CitaTIServiceTests
    {
        private static CitaTIService CreateService(MyDbContext db, RecordingEmailService? emailService = null) =>
            new(db, emailService ?? new RecordingEmailService(), NullLogger<CitaTIService>.Instance);

        private static int SeedTipoCaso(MyDbContext db, bool requiereAgendarCita, string nombre = "Visita técnica")
        {
            var tipo = new TipoCaso { Nombre = nombre, RequiereAgendarCita = requiereAgendarCita };
            db.TiposCaso.Add(tipo);
            db.SaveChanges();
            return tipo.Id;
        }

        private static (int UserSystemId, Users Persona) SeedTecnico(MyDbContext db, string username, string roleName)
        {
            var role = db.Rols.FirstOrDefault(r => r.Name == roleName) ?? new Rol { Name = roleName };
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

            return (userSystem.Id, persona);
        }

        private static Users SeedPersonaAtendida(MyDbContext db, string name)
        {
            var persona = new Users
            {
                Name = name,
                LastName = "Atendida",
                Email = $"{name.ToLowerInvariant()}@empresa.local",
                EmailTeams = $"{name.ToLowerInvariant()}@empresa.local"
            };
            db.Users.Add(persona);
            db.SaveChanges();
            return persona;
        }

        private static int SeedCaso(MyDbContext db, int personaId, int tipoCasoId, string asunto = "Asunto de prueba")
        {
            var caso = new CasoTI
            {
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                PersonaUserId = personaId,
                TipoCasoId = tipoCasoId,
                Asunto = asunto,
                Estado = CasoTIEstado.Abierto,
                CreatedAtUtc = DateTime.UtcNow
            };
            db.CasosTI.Add(caso);
            db.SaveChanges();
            return caso.Id;
        }

        // Un slot válido lejos en el futuro, inmune a la fecha/hora real en que corra el test.
        private static DateTime PickFutureSlot()
        {
            var day = DateOnly.FromDateTime(DateTime.Now.AddYears(5));
            while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                day = day.AddDays(1);
            }

            return AppointmentScheduleRules.GetValidSlotsForDay(day)[0];
        }

        // Slot válido dentro de la ventana de 14 días que GetAvailableSlotsAsync genera por
        // defecto (a diferencia de PickFutureSlot, que deliberadamente cae años después para
        // no interferir con pruebas de ScheduleAsync/CancelAsync).
        private static DateTime PickNearFutureSlot()
        {
            var day = DateOnly.FromDateTime(DateTime.Now);
            for (var i = 0; i < 14; i++)
            {
                var slots = AppointmentScheduleRules.GetValidSlotsForDay(day)
                    .Where(s => s > DateTime.Now.AddMinutes(1))
                    .ToList();
                if (slots.Count > 0)
                {
                    return slots[0];
                }

                day = day.AddDays(1);
            }

            throw new InvalidOperationException("No se encontró un slot cercano válido para el test.");
        }

        private static DateTime PickPastSlot()
        {
            var day = DateOnly.FromDateTime(DateTime.Now.AddYears(-5));
            while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            {
                day = day.AddDays(1);
            }

            return AppointmentScheduleRules.GetValidSlotsForDay(day)[0];
        }

        [Fact]
        public async Task GetAvailableSlotsAsync_TipoCasoDoesNotRequireAgendarCita_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: false);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.GetAvailableSlotsAsync(casoId, persona.Id, AuthBootstrapper.ColaboradorRoleName));
        }

        [Fact]
        public async Task GetAvailableSlotsAsync_ColaboradorOwnCaso_ReturnsSlots()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);

            var vm = await service.GetAvailableSlotsAsync(casoId, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.NotEmpty(vm.Dias);
            Assert.All(vm.Dias, d => Assert.NotEmpty(d.Slots));
        }

        [Fact]
        public async Task GetAvailableSlotsAsync_ColaboradorOtherCaso_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var otraPersona = SeedPersonaAtendida(db, "Persona2");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.GetAvailableSlotsAsync(casoId, otraPersona.Id, AuthBootstrapper.ColaboradorRoleName));
        }

        [Fact]
        public async Task GetAvailableSlotsAsync_ExcludesAlreadyBookedSlot()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var otroCasoId = SeedCaso(db, persona.Id, tipoCasoId, "Otro asunto");
            var service = CreateService(db);
            var slot = PickNearFutureSlot();

            await service.ScheduleAsync(otroCasoId, slot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var vm = await service.GetAvailableSlotsAsync(casoId, persona.Id, AuthBootstrapper.ColaboradorRoleName);
            var dia = vm.Dias.Single(d => d.Dia == DateOnly.FromDateTime(slot));
            var slotVm = dia.Slots.Single(s => s.FechaHora == slot);
            Assert.False(slotVm.Disponible);
        }

        [Fact]
        public async Task ScheduleAsync_ValidSlot_CreatesCitaAndSendsConfirmationAndNotifiesTecnicos()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var (tecnicoId, _) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var emailService = new RecordingEmailService();
            var service = CreateService(db, emailService);
            var slot = PickFutureSlot();

            var citaId = await service.ScheduleAsync(casoId, slot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var cita = await db.CitasTI.SingleAsync(c => c.Id == citaId);
            Assert.Equal(CitaTIEstado.Programada, cita.Estado);
            Assert.Equal(slot, cita.FechaHora);
            Assert.Contains(emailService.Sent, s => s.ToEmail == persona.Email);
            Assert.Contains(emailService.Sent, s => s.ToEmail!.Contains("tec1"));
        }

        [Fact]
        public async Task ScheduleAsync_PastSlot_ThrowsAndDoesNotCreateRow()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleAsync(casoId, PickPastSlot(), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));
            Assert.Empty(db.CitasTI);
        }

        [Fact]
        public async Task ScheduleAsync_OutsideBusinessHours_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);
            var fueraDeHorario = DateOnly.FromDateTime(PickFutureSlot()).ToDateTime(new TimeOnly(19, 0));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleAsync(casoId, fueraDeHorario, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));
            Assert.Empty(db.CitasTI);
        }

        [Fact]
        public async Task ScheduleAsync_DuringLunch_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);
            var enAlmuerzo = DateOnly.FromDateTime(PickFutureSlot()).ToDateTime(new TimeOnly(13, 0));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleAsync(casoId, enAlmuerzo, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));
            Assert.Empty(db.CitasTI);
        }

        [Fact]
        public async Task ScheduleAsync_Weekend_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);

            var futureDay = DateOnly.FromDateTime(DateTime.Now.AddYears(5));
            while (futureDay.DayOfWeek != DayOfWeek.Saturday)
            {
                futureDay = futureDay.AddDays(1);
            }

            var sabado = futureDay.ToDateTime(new TimeOnly(9, 0));

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleAsync(casoId, sabado, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));
            Assert.Empty(db.CitasTI);
        }

        [Fact]
        public async Task ScheduleAsync_SlotAlreadyTaken_ThrowsAndDoesNotCreateSecondRow()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var otroCasoId = SeedCaso(db, persona.Id, tipoCasoId, "Otro asunto");
            var service = CreateService(db);
            var slot = PickFutureSlot();
            await service.ScheduleAsync(casoId, slot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleAsync(otroCasoId, slot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));

            Assert.Single(db.CitasTI.Where(c => c.FechaHora == slot && c.Estado == CitaTIEstado.Programada));
        }

        [Fact]
        public async Task ScheduleAsync_TipoCasoDoesNotRequireAgendarCita_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: false);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleAsync(casoId, PickFutureSlot(), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName));
            Assert.Empty(db.CitasTI);
        }

        [Fact]
        public async Task ScheduleAsync_ColaboradorOtherCaso_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var otraPersona = SeedPersonaAtendida(db, "Persona2");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleAsync(casoId, PickFutureSlot(), 1, otraPersona.Id, AuthBootstrapper.ColaboradorRoleName));
        }

        [Fact]
        public async Task ScheduleAsync_EmailServiceThrows_StillCreatesCita()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var emailService = new RecordingEmailService { ThrowOnSend = true };
            var service = CreateService(db, emailService);

            var citaId = await service.ScheduleAsync(casoId, PickFutureSlot(), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            Assert.NotEqual(0, citaId);
            Assert.NotEmpty(db.CitasTI.Where(c => c.Id == citaId && c.Estado == CitaTIEstado.Programada));
        }

        [Fact]
        public async Task ScheduleAsync_Reprogramming_CancelsOldAndCreatesNew()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);
            var firstSlot = PickFutureSlot();
            var secondSlot = firstSlot.AddDays(1);
            while (!AppointmentScheduleRules.IsValidSlotStart(secondSlot))
            {
                secondSlot = secondSlot.AddDays(1);
            }

            var firstCitaId = await service.ScheduleAsync(casoId, firstSlot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);
            var secondCitaId = await service.ScheduleAsync(casoId, secondSlot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var firstCita = await db.CitasTI.SingleAsync(c => c.Id == firstCitaId);
            var secondCita = await db.CitasTI.SingleAsync(c => c.Id == secondCitaId);
            Assert.Equal(CitaTIEstado.Cancelada, firstCita.Estado);
            Assert.Equal(CitaTIEstado.Programada, secondCita.Estado);
        }

        [Fact]
        public async Task CancelAsync_Owner_CancelsAndFreesSlot()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);
            var slot = PickFutureSlot();
            var citaId = await service.ScheduleAsync(casoId, slot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            await service.CancelAsync(citaId, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var cita = await db.CitasTI.SingleAsync(c => c.Id == citaId);
            Assert.Equal(CitaTIEstado.Cancelada, cita.Estado);

            var otroCasoId = SeedCaso(db, persona.Id, tipoCasoId, "Otro asunto");
            var nuevaCitaId = await service.ScheduleAsync(otroCasoId, slot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);
            Assert.NotEqual(0, nuevaCitaId);
        }

        [Fact]
        public async Task CancelAsync_Auditor_ThrowsEvenIfCasoResuelto()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var (auditorId, auditorPersona) = SeedTecnico(db, "aud1", AuthBootstrapper.AuditorRoleName);
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);
            var citaId = await service.ScheduleAsync(casoId, PickFutureSlot(), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var caso = await db.CasosTI.SingleAsync(c => c.Id == casoId);
            caso.Estado = CasoTIEstado.Resuelto;
            await db.SaveChangesAsync();

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.CancelAsync(citaId, auditorId, auditorPersona.Id, AuthBootstrapper.AuditorRoleName));
        }

        [Fact]
        public async Task CancelAsync_AdminOrTecnico_CanCancelOnBehalfOfPersona()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var (tecnicoId, tecnicoPersona) = SeedTecnico(db, "tec1", AuthBootstrapper.TecnicoSistemasRoleName);
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);
            var citaId = await service.ScheduleAsync(casoId, PickFutureSlot(), 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            await service.CancelAsync(citaId, tecnicoId, tecnicoPersona.Id, AuthBootstrapper.TecnicoSistemasRoleName);

            var cita = await db.CitasTI.SingleAsync(c => c.Id == citaId);
            Assert.Equal(CitaTIEstado.Cancelada, cita.Estado);
        }

        [Fact]
        public async Task GetAgendaAsync_OnlyReturnsProgramada_OrderedByFecha()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: true);
            var caso1Id = SeedCaso(db, persona.Id, tipoCasoId, "Primero");
            var caso2Id = SeedCaso(db, persona.Id, tipoCasoId, "Segundo");
            var service = CreateService(db);
            var earlierSlot = PickFutureSlot();
            var laterSlot = earlierSlot.AddDays(1);
            while (!AppointmentScheduleRules.IsValidSlotStart(laterSlot))
            {
                laterSlot = laterSlot.AddDays(1);
            }

            await service.ScheduleAsync(caso2Id, laterSlot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);
            var caso1CitaId = await service.ScheduleAsync(caso1Id, earlierSlot, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);
            await service.CancelAsync(caso1CitaId, 1, persona.Id, AuthBootstrapper.ColaboradorRoleName);

            var agenda = await service.GetAgendaAsync();

            Assert.Single(agenda);
            Assert.Equal(caso2Id, agenda[0].CasoId);
        }

        [Fact]
        public async Task ScheduleWithinTransactionAsync_SlotAlreadyTaken_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona1 = SeedPersonaAtendida(db, "Persona1");
            var persona2 = SeedPersonaAtendida(db, "Persona2");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: false);
            var caso1Id = SeedCaso(db, persona1.Id, tipoCasoId);
            var caso2Id = SeedCaso(db, persona2.Id, tipoCasoId);
            var service = CreateService(db);
            var slot = PickFutureSlot();

            await service.ScheduleWithinTransactionAsync(caso1Id, slot, 1);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.ScheduleWithinTransactionAsync(caso2Id, slot, 1));

            Assert.Single(await db.CitasTI.Where(c => c.FechaHora == slot && c.Estado == CitaTIEstado.Programada).ToListAsync());
        }

        [Fact]
        public async Task GetWeekAvailabilityAsync_ReturnsFiveWeekdays_WithReservedSlotMarkedUnavailable()
        {
            using var db = TestHelpers.CreateDbContext();
            var persona = SeedPersonaAtendida(db, "Persona1");
            var tipoCasoId = SeedTipoCaso(db, requiereAgendarCita: false);
            var casoId = SeedCaso(db, persona.Id, tipoCasoId);
            var service = CreateService(db);
            var slot = PickFutureSlot();

            await service.ScheduleWithinTransactionAsync(casoId, slot, 1);

            var vm = await service.GetWeekAvailabilityAsync(DateOnly.FromDateTime(slot), AuthBootstrapper.ColaboradorRoleName);

            Assert.Equal(5, vm.Dias.Count);
            Assert.All(vm.Dias, d => Assert.True(d.Dia.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)));
            var diaReservado = vm.Dias.Single(d => d.Dia == DateOnly.FromDateTime(slot));
            var slotReservado = diaReservado.Slots.Single(s => s.FechaHora == slot);
            Assert.False(slotReservado.Disponible);
        }

        [Fact]
        public async Task GetWeekAvailabilityAsync_AuditorRole_Throws()
        {
            using var db = TestHelpers.CreateDbContext();
            var service = CreateService(db);

            await Assert.ThrowsAsync<InvalidOperationException>(
                () => service.GetWeekAvailabilityAsync(DateOnly.FromDateTime(DateTime.Now), AuthBootstrapper.AuditorRoleName));
        }
    }
}
