using Gestor_Equipos.Data;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models;
using GestorEquipos.Models.ViewModels.CitaTI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gestor_Equipos.Services.Implementations
{
    public class CitaTIService : ICitaTIService
    {
        private readonly MyDbContext _dbContext;
        private readonly IEmailService _emailService;
        private readonly ILogger<CitaTIService> _logger;

        public CitaTIService(MyDbContext dbContext, IEmailService emailService, ILogger<CitaTIService> logger)
        {
            _dbContext = dbContext;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<CitaTIAgendarViewModel> GetAvailableSlotsAsync(
            int casoId, int actingUsersId, string actingUserRole, int diasAdelante = 14, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI
                .Include(c => c.TipoCaso)
                .SingleOrDefaultAsync(c => c.Id == casoId, ct)
                ?? throw new InvalidOperationException("Caso no encontrado.");

            if (!CasoTIAccessRules.CanAccessCaso(caso, actingUsersId, actingUserRole))
            {
                throw new InvalidOperationException("No tienes acceso a este caso.");
            }

            if (!caso.TipoCaso.RequiereAgendarCita)
            {
                throw new InvalidOperationException("Este tipo de caso no requiere agendar cita.");
            }

            var today = DateOnly.FromDateTime(DateTime.Now);
            var rangeEnd = today.AddDays(diasAdelante);
            var rangeEndExclusive = rangeEnd.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var reservedSlots = await _dbContext.CitasTI
                .Where(c => c.Estado == CitaTIEstado.Programada
                    && c.FechaHora >= today.ToDateTime(TimeOnly.MinValue)
                    && c.FechaHora < rangeEndExclusive)
                .Select(c => c.FechaHora)
                .ToListAsync(ct);
            var reservedSet = reservedSlots.ToHashSet();

            var vm = new CitaTIAgendarViewModel { CasoId = casoId };

            for (var day = today; day <= rangeEnd; day = day.AddDays(1))
            {
                var slotsOfDay = AppointmentScheduleRules.GetValidSlotsForDay(day)
                    .Where(s => s > DateTime.Now)
                    .Select(s => new CitaTISlotViewModel { FechaHora = s, Disponible = !reservedSet.Contains(s) })
                    .ToList();

                if (slotsOfDay.Count == 0)
                {
                    continue;
                }

                vm.Dias.Add(new CitaTIAvailableDayViewModel { Dia = day, Slots = slotsOfDay });
            }

            return vm;
        }

        public async Task<CitaTIWeekAvailabilityViewModel> GetWeekAvailabilityAsync(
            DateOnly weekStart, string actingUserRole, CancellationToken ct = default)
        {
            if (actingUserRole == AuthBootstrapper.AuditorRoleName)
            {
                throw new InvalidOperationException("No tienes permiso para agendar citas.");
            }

            var today = DateOnly.FromDateTime(DateTime.Now);
            var currentWeekMonday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
            var monday = weekStart.AddDays(-(((int)weekStart.DayOfWeek + 6) % 7));
            if (monday < currentWeekMonday)
            {
                // No se permite navegar a semanas pasadas — no hay nada que agendar ahí.
                monday = currentWeekMonday;
            }

            var friday = monday.AddDays(4);
            var rangeEndExclusive = friday.AddDays(1).ToDateTime(TimeOnly.MinValue);

            var reservedSlots = await _dbContext.CitasTI
                .Where(c => c.Estado == CitaTIEstado.Programada
                    && c.FechaHora >= monday.ToDateTime(TimeOnly.MinValue)
                    && c.FechaHora < rangeEndExclusive)
                .Select(c => c.FechaHora)
                .ToListAsync(ct);
            var reservedSet = reservedSlots.ToHashSet();

            var vm = new CitaTIWeekAvailabilityViewModel { WeekStart = monday, WeekEnd = friday };

            for (var day = monday; day <= friday; day = day.AddDays(1))
            {
                var slotsOfDay = AppointmentScheduleRules.GetValidSlotsForDay(day)
                    .Where(s => s > DateTime.Now)
                    .Select(s => new CitaTISlotViewModel { FechaHora = s, Disponible = !reservedSet.Contains(s) })
                    .ToList();

                vm.Dias.Add(new CitaTIAvailableDayViewModel { Dia = day, Slots = slotsOfDay });
            }

            vm.PrevWeekStart = monday.AddDays(-7).ToString("yyyy-MM-dd");
            vm.NextWeekStart = monday.AddDays(7).ToString("yyyy-MM-dd");
            vm.CanGoToPrevWeek = monday > currentWeekMonday;

            return vm;
        }

        public async Task<int> ScheduleAsync(
            int casoId, DateTime fechaHora, int actingUserSystemId, int actingUsersId, string actingUserRole,
            Func<int, string>? buildCaseUrl = null, CancellationToken ct = default)
        {
            if (actingUserRole == AuthBootstrapper.AuditorRoleName)
            {
                throw new InvalidOperationException("No tienes permiso para agendar citas.");
            }

            var caso = await _dbContext.CasosTI
                .Include(c => c.TipoCaso)
                .Include(c => c.Persona)
                .SingleOrDefaultAsync(c => c.Id == casoId, ct)
                ?? throw new InvalidOperationException("Caso no encontrado.");

            if (!CasoTIAccessRules.CanAccessCaso(caso, actingUsersId, actingUserRole))
            {
                throw new InvalidOperationException("No tienes acceso a este caso.");
            }

            if (!caso.TipoCaso.RequiereAgendarCita)
            {
                throw new InvalidOperationException("Este tipo de caso no requiere agendar cita.");
            }

            // Nunca se confía en que el cliente solo llegue aquí desde el formulario correcto —
            // se revalida el horario exactamente igual que GetAvailableSlotsAsync lo construyó.
            if (fechaHora <= DateTime.Now)
            {
                throw new InvalidOperationException("No puedes agendar una cita en el pasado.");
            }

            if (!AppointmentScheduleRules.IsValidSlotStart(fechaHora))
            {
                throw new InvalidOperationException(
                    "Selecciona un horario válido dentro del horario de atención (lunes a viernes, 8:30 a 16:30, excepto el almuerzo de 12:30 a 14:00).");
            }

            var citaId = 0;
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
                citaId = await ScheduleWithinTransactionAsync(casoId, fechaHora, actingUserSystemId, ct);
                await transaction.CommitAsync(ct);
            });

            // Best-effort: la cita ya quedó persistida y visible para el mismo usuario en
            // cualquier momento — el correo es cortesía, no el único canal (a diferencia del
            // RatingToken en CasoTIService.ResolveAsync), así que un fallo no revierte nada.
            await NotifyCitaScheduledAsync(casoId, buildCaseUrl, ct);

            return citaId;
        }

        public async Task<int> ScheduleWithinTransactionAsync(int casoId, DateTime fechaHora, int actingUserSystemId, CancellationToken ct = default)
        {
            // Si el caso ya tiene una cita activa, esto es una reprogramación: se cancela y
            // se persiste antes de comprobar disponibilidad, para que el chequeo de abajo
            // nunca confunda el slot anterior de este mismo caso con uno "tomado por otro".
            var citaExistente = await _dbContext.CitasTI
                .SingleOrDefaultAsync(c => c.CasoTIId == casoId && c.Estado == CitaTIEstado.Programada, ct);
            if (citaExistente is not null)
            {
                citaExistente.Estado = CitaTIEstado.Cancelada;
                await _dbContext.SaveChangesAsync(ct);
            }

            var yaReservado = await _dbContext.CitasTI
                .AnyAsync(c => c.FechaHora == fechaHora && c.Estado == CitaTIEstado.Programada, ct);
            if (yaReservado)
            {
                throw new InvalidOperationException("Ese horario ya fue reservado por otra persona. Elige otro.");
            }

            var cita = new CitaTI
            {
                CasoTIId = casoId,
                FechaHora = fechaHora,
                DurationMinutes = AppointmentScheduleRules.SlotDurationMinutes,
                Estado = CitaTIEstado.Programada,
                CreatedAtUtc = DateTime.UtcNow,
                CreatedByUserSystemId = actingUserSystemId
            };
            _dbContext.CitasTI.Add(cita);
            await _dbContext.SaveChangesAsync(ct);

            return cita.Id;
        }

        public async Task NotifyCitaScheduledAsync(int casoId, Func<int, string>? buildCaseUrl, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI.Include(c => c.Persona).SingleAsync(c => c.Id == casoId, ct);
            var cita = await _dbContext.CitasTI
                .Where(c => c.CasoTIId == casoId && c.Estado == CitaTIEstado.Programada)
                .SingleAsync(ct);

            await NotifyScheduledAsync(caso, cita.FechaHora, buildCaseUrl, ct);
        }

        public async Task CancelAsync(
            int citaId, int actingUserSystemId, int actingUsersId, string actingUserRole,
            Func<int, string>? buildCaseUrl = null, CancellationToken ct = default)
        {
            // Auditor es rol de solo lectura en todo el sistema — bloqueado explícitamente aquí
            // aunque CanAccessCaso lo deje pasar para casos Resueltos.
            if (actingUserRole == AuthBootstrapper.AuditorRoleName)
            {
                throw new InvalidOperationException("No tienes permiso para cancelar citas.");
            }

            var cita = await _dbContext.CitasTI
                .Include(c => c.CasoTI).ThenInclude(c => c.Persona)
                .SingleOrDefaultAsync(c => c.Id == citaId, ct)
                ?? throw new InvalidOperationException("La cita no existe.");

            if (!CasoTIAccessRules.CanAccessCaso(cita.CasoTI, actingUsersId, actingUserRole))
            {
                throw new InvalidOperationException("No tienes acceso a este caso.");
            }

            if (cita.Estado != CitaTIEstado.Programada)
            {
                throw new InvalidOperationException("Esta cita ya no está programada.");
            }

            cita.Estado = CitaTIEstado.Cancelada;
            await _dbContext.SaveChangesAsync(ct);

            await NotifyCancelledAsync(cita, actingUserRole, buildCaseUrl, ct);
        }

        public async Task<List<CitaTIAgendaItemViewModel>> GetAgendaAsync(DateOnly? desde = null, DateOnly? hasta = null, CancellationToken ct = default)
        {
            var query = _dbContext.CitasTI
                .Include(c => c.CasoTI).ThenInclude(c => c.Persona)
                .Include(c => c.CasoTI).ThenInclude(c => c.TipoCaso)
                .Where(c => c.Estado == CitaTIEstado.Programada);

            if (desde.HasValue)
            {
                query = query.Where(c => c.FechaHora >= desde.Value.ToDateTime(TimeOnly.MinValue));
            }

            if (hasta.HasValue)
            {
                query = query.Where(c => c.FechaHora <= hasta.Value.ToDateTime(TimeOnly.MaxValue));
            }

            var citas = await query.OrderBy(c => c.FechaHora).ToListAsync(ct);

            return citas.Select(c => new CitaTIAgendaItemViewModel
            {
                Id = c.Id,
                FechaHora = c.FechaHora,
                DurationMinutes = c.DurationMinutes,
                CasoId = c.CasoTIId,
                Asunto = c.CasoTI.Asunto ?? "-",
                PersonaNombre = $"{c.CasoTI.Persona.Name} {c.CasoTI.Persona.LastName}",
                TipoCasoNombre = c.CasoTI.TipoCaso.Nombre
            }).ToList();
        }

        private async Task NotifyScheduledAsync(CasoTI caso, DateTime fechaHora, Func<int, string>? buildCaseUrl, CancellationToken ct)
        {
            var personaNombre = $"{caso.Persona.Name} {caso.Persona.LastName}";
            var caseUrl = buildCaseUrl?.Invoke(caso.Id);

            if (!string.IsNullOrWhiteSpace(caso.Persona.Email))
            {
                try
                {
                    await _emailService.SendAsync(
                        caso.Persona.Email,
                        personaNombre,
                        "Cita de soporte TI confirmada",
                        BuildCitaConfirmacionEmailBody(personaNombre, fechaHora, caseUrl),
                        Array.Empty<EmailAttachment>(),
                        ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo enviar confirmación de cita del caso {CasoId} a {Email}.", caso.Id, caso.Persona.Email);
                }
            }

            var tecnicos = await _dbContext.UserSystems
                .Include(us => us.User)
                .Where(us => us.Rol.Name == AuthBootstrapper.TecnicoSistemasRoleName && us.User.Activo)
                .ToListAsync(ct);

            var body = BuildCitaNotificacionTecnicoEmailBody(personaNombre, fechaHora, caso.Asunto ?? "(sin asunto)", caseUrl);
            foreach (var tecnico in tecnicos)
            {
                if (string.IsNullOrWhiteSpace(tecnico.User.Email))
                {
                    continue;
                }

                try
                {
                    await _emailService.SendAsync(
                        tecnico.User.Email,
                        $"{tecnico.User.Name} {tecnico.User.LastName}",
                        "Nueva cita de soporte TI agendada",
                        body,
                        Array.Empty<EmailAttachment>(),
                        ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo notificar la cita del caso {CasoId} al técnico {TecnicoEmail}.", caso.Id, tecnico.User.Email);
                }
            }
        }

        private async Task NotifyCancelledAsync(CitaTI cita, string actingUserRole, Func<int, string>? buildCaseUrl, CancellationToken ct)
        {
            var personaNombre = $"{cita.CasoTI.Persona.Name} {cita.CasoTI.Persona.LastName}";
            var caseUrl = buildCaseUrl?.Invoke(cita.CasoTIId);

            // Si cancela el staff, se avisa a la persona; si cancela la propia persona, se avisa
            // a los técnicos — mismo criterio best-effort que NotifyScheduledAsync.
            if (actingUserRole != AuthBootstrapper.ColaboradorRoleName)
            {
                if (!string.IsNullOrWhiteSpace(cita.CasoTI.Persona.Email))
                {
                    try
                    {
                        await _emailService.SendAsync(
                            cita.CasoTI.Persona.Email,
                            personaNombre,
                            "Tu cita de soporte TI fue cancelada",
                            BuildCitaCanceladaEmailBody(personaNombre, cita.FechaHora, caseUrl),
                            Array.Empty<EmailAttachment>(),
                            ct);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "No se pudo notificar la cancelación de la cita {CitaId} a {Email}.", cita.Id, cita.CasoTI.Persona.Email);
                    }
                }

                return;
            }

            var tecnicos = await _dbContext.UserSystems
                .Include(us => us.User)
                .Where(us => us.Rol.Name == AuthBootstrapper.TecnicoSistemasRoleName && us.User.Activo)
                .ToListAsync(ct);

            foreach (var tecnico in tecnicos)
            {
                if (string.IsNullOrWhiteSpace(tecnico.User.Email))
                {
                    continue;
                }

                try
                {
                    await _emailService.SendAsync(
                        tecnico.User.Email,
                        $"{tecnico.User.Name} {tecnico.User.LastName}",
                        "Cita de soporte TI cancelada",
                        BuildCitaCanceladaEmailBody(personaNombre, cita.FechaHora, caseUrl),
                        Array.Empty<EmailAttachment>(),
                        ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo notificar la cancelación de la cita {CitaId} al técnico {TecnicoEmail}.", cita.Id, tecnico.User.Email);
                }
            }
        }

        private static string BuildCitaConfirmacionEmailBody(string personaNombre, DateTime fechaHora, string? caseUrl)
        {
            var enlace = caseUrl is null ? "" : $"""<p><a href="{caseUrl}">Ver el caso</a></p>""";
            return $"""
                <p>Hola {personaNombre},</p>
                <p>Tu cita de soporte TI quedó agendada para el <strong>{fechaHora:dd/MM/yyyy HH:mm}</strong>.</p>
                {enlace}
                """;
        }

        private static string BuildCitaNotificacionTecnicoEmailBody(string personaNombre, DateTime fechaHora, string asunto, string? caseUrl)
        {
            var enlace = caseUrl is null ? "" : $"""<p><a href="{caseUrl}">Ver el caso</a></p>""";
            return $"""
                <p>Se agendó una nueva cita de soporte TI:</p>
                <p><strong>Persona:</strong> {personaNombre}<br/>
                <strong>Asunto:</strong> {asunto}<br/>
                <strong>Fecha y hora:</strong> {fechaHora:dd/MM/yyyy HH:mm}</p>
                {enlace}
                """;
        }

        private static string BuildCitaCanceladaEmailBody(string personaNombre, DateTime fechaHora, string? caseUrl)
        {
            var enlace = caseUrl is null ? "" : $"""<p><a href="{caseUrl}">Ver el caso</a></p>""";
            return $"""
                <p>La cita de soporte TI de {personaNombre} programada para el <strong>{fechaHora:dd/MM/yyyy HH:mm}</strong> fue cancelada.</p>
                {enlace}
                """;
        }
    }
}
