using Gestor_Equipos.Data;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models;
using GestorEquipos.Models.ViewModels.SalaVirtual;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Gestor_Equipos.Services.Implementations
{
    public class SalaVirtualService : ISalaVirtualService
    {
        private readonly MyDbContext _dbContext;
        private readonly IZoomMeetingClient _zoomClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<SalaVirtualService> _logger;

        public SalaVirtualService(MyDbContext dbContext, IZoomMeetingClient zoomClient, IConfiguration configuration, ILogger<SalaVirtualService> logger)
        {
            _dbContext = dbContext;
            _zoomClient = zoomClient;
            _configuration = configuration;
            _logger = logger;
        }

        private List<string> GetConfiguredAccounts() =>
            _configuration.GetSection("Zoom:Accounts").Get<string[]>()?.ToList() ?? new List<string>();

        public async Task<SalaVirtualAgendaViewModel> GetDisponibilidadAsync(
            int actingUsersId, string actingUserRole, int diasAdelante = 14, CancellationToken ct = default)
        {
            var accounts = GetConfiguredAccounts();

            // Auto-sync: si Administrador/Técnico borraron una reunión directo en Zoom, se
            // detecta aquí y se libera el horario — mismo patrón lazy-on-GET que
            // MaintenanceCampaignService.SyncOpenPeriodsAsync, sin IHostedService.
            var reservasActivas = await _dbContext.SalaVirtualReservas
                .Where(r => r.Estado == SalaVirtualReservaEstado.Programada)
                .ToListAsync(ct);

            var huboCambios = false;
            foreach (var reserva in reservasActivas)
            {
                if (!await _zoomClient.MeetingExistsAsync(reserva.ZoomMeetingId, ct))
                {
                    reserva.Estado = SalaVirtualReservaEstado.Cancelada;
                    huboCambios = true;
                }
            }

            if (huboCambios)
            {
                await _dbContext.SaveChangesAsync(ct);
                reservasActivas = reservasActivas.Where(r => r.Estado == SalaVirtualReservaEstado.Programada).ToList();
            }

            var horizonte = DateTime.Now.AddDays(diasAdelante);
            List<(DateTime Start, DateTime End)>? ocupadoAcumulado = null;

            foreach (var account in accounts)
            {
                var busyDb = reservasActivas
                    .Where(r => r.ZoomAccountEmail == account)
                    .Select(r => (r.FechaHoraInicio, r.FechaHoraInicio.AddMinutes(r.DurationMinutes)));

                var busyLive = await _zoomClient.GetUpcomingMeetingsAsync(account, ct);
                var busyAccount = busyDb.Concat(busyLive).ToList();

                ocupadoAcumulado = ocupadoAcumulado is null
                    ? busyAccount
                    : TimeRangeUtils.GetOverlaps(ocupadoAcumulado, busyAccount);
            }

            var ocupados = (ocupadoAcumulado ?? new List<(DateTime Start, DateTime End)>())
                .Where(o => o.Start <= horizonte)
                .OrderBy(o => o.Start)
                .Select(o => new SalaVirtualOcupacionViewModel { Inicio = o.Start, Fin = o.End })
                .ToList();

            var misReservas = new List<SalaVirtualReservaViewModel>();
            if (actingUserRole == AuthBootstrapper.ColaboradorRoleName)
            {
                misReservas = await _dbContext.SalaVirtualReservas
                    .Where(r => r.CreatedByUsersId == actingUsersId)
                    .OrderByDescending(r => r.FechaHoraInicio)
                    .Select(r => new SalaVirtualReservaViewModel
                    {
                        Id = r.Id,
                        Asunto = r.Asunto,
                        FechaHoraInicio = r.FechaHoraInicio,
                        DurationMinutes = r.DurationMinutes,
                        Grabar = r.Grabar,
                        JoinUrl = r.ZoomJoinUrl,
                        MeetingId = r.ZoomMeetingId,
                        Passcode = r.ZoomPasscode,
                        Estado = r.Estado
                    })
                    .ToListAsync(ct);
            }

            return new SalaVirtualAgendaViewModel
            {
                Ocupados = ocupados,
                MisReservas = misReservas,
                PuedeReservar = actingUserRole == AuthBootstrapper.ColaboradorRoleName
            };
        }

        public async Task<int> ReservarAsync(SalaVirtualReservarViewModel vm, int actingUsersId, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(vm.Asunto))
            {
                throw new InvalidOperationException("El asunto es obligatorio.");
            }

            if (vm.FechaHoraInicio <= DateTime.Now)
            {
                throw new InvalidOperationException("No puedes reservar una sala virtual en el pasado.");
            }

            if (vm.DurationMinutes < 1 || vm.DurationMinutes > 480)
            {
                throw new InvalidOperationException("La duración debe estar entre 1 y 480 minutos.");
            }

            var accounts = GetConfiguredAccounts();
            if (accounts.Count == 0)
            {
                throw new InvalidOperationException("No hay cuentas de Zoom configuradas.");
            }

            var requestStart = vm.FechaHoraInicio;
            var requestEnd = vm.FechaHoraInicio.AddMinutes(vm.DurationMinutes);

            var reservaId = 0;
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);

                string? cuentaLibre = null;
                foreach (var account in accounts)
                {
                    var ocupadaEnBd = await _dbContext.SalaVirtualReservas.AnyAsync(r =>
                        r.ZoomAccountEmail == account &&
                        r.Estado == SalaVirtualReservaEstado.Programada &&
                        r.FechaHoraInicio < requestEnd &&
                        requestStart < r.FechaHoraInicio.AddMinutes(r.DurationMinutes), ct);

                    if (ocupadaEnBd)
                    {
                        continue;
                    }

                    // Defensa extra: Administrador/Técnico pueden crear reuniones directo en
                    // Zoom sin pasar por el aplicativo — se revisa también en vivo antes de
                    // asignar esta cuenta.
                    var reunionesVivo = await _zoomClient.GetUpcomingMeetingsAsync(account, ct);
                    var ocupadaEnZoom = reunionesVivo.Any(m => m.Start < requestEnd && requestStart < m.End);

                    if (!ocupadaEnZoom)
                    {
                        cuentaLibre = account;
                        break;
                    }
                }

                if (cuentaLibre is null)
                {
                    throw new InvalidOperationException("Ese horario ya está completamente ocupado en ambas salas virtuales. Elige otro.");
                }

                var zoomResult = await _zoomClient.CreateMeetingAsync(cuentaLibre, vm.Asunto, vm.FechaHoraInicio, vm.DurationMinutes, vm.Grabar, ct);

                var reserva = new SalaVirtualReserva
                {
                    Asunto = vm.Asunto,
                    FechaHoraInicio = vm.FechaHoraInicio,
                    DurationMinutes = vm.DurationMinutes,
                    Grabar = vm.Grabar,
                    Estado = SalaVirtualReservaEstado.Programada,
                    ZoomAccountEmail = cuentaLibre,
                    ZoomMeetingId = zoomResult.MeetingId,
                    ZoomJoinUrl = zoomResult.JoinUrl,
                    ZoomPasscode = zoomResult.Passcode,
                    CreatedAtUtc = DateTime.UtcNow,
                    CreatedByUsersId = actingUsersId
                };

                _dbContext.SalaVirtualReservas.Add(reserva);
                await _dbContext.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);

                reservaId = reserva.Id;
            });

            return reservaId;
        }

        public async Task CancelarAsync(int reservaId, int actingUsersId, CancellationToken ct = default)
        {
            var reserva = await _dbContext.SalaVirtualReservas.SingleOrDefaultAsync(r => r.Id == reservaId, ct)
                ?? throw new InvalidOperationException("La reserva no existe.");

            if (reserva.CreatedByUsersId != actingUsersId)
            {
                throw new InvalidOperationException("No puedes cancelar una reserva que no es tuya.");
            }

            if (reserva.Estado != SalaVirtualReservaEstado.Programada)
            {
                throw new InvalidOperationException("Esta reserva ya no está programada.");
            }

            try
            {
                await _zoomClient.DeleteMeetingAsync(reserva.ZoomMeetingId, ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo borrar en Zoom la reunión {MeetingId} de la reserva {ReservaId}.", reserva.ZoomMeetingId, reserva.Id);
            }

            reserva.Estado = SalaVirtualReservaEstado.Cancelada;
            await _dbContext.SaveChangesAsync(ct);
        }
    }
}
