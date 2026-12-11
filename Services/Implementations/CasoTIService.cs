using Gestor_Equipos.Data;
using Gestor_Equipos.Services.Auth;
using GestorEquipos.Models;
using GestorEquipos.Models.ViewModels.CasoTI;
using GestorEquipos.Models.ViewModels.CitaTI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gestor_Equipos.Services.Implementations
{
    public class CasoTIService : ICasoTIService
    {
        // Más estricto que PhotoProcessor.MaxUploadBytes (8 MB, usado por Desktop/Peripheral/...)
        // — la foto de un caso se guarda en base64 dentro de la fila (CasoTI.FotoBase64), así que
        // conviene acotarla más agresivo. También se valida en el cliente (casoti-foto-clear.js)
        // antes de enviar, esto es la defensa de servidor por si el JS se saltea.
        public const long MaxFotoUploadBytes = 2L * 1024 * 1024;

        // Mucho menor que PhotoProcessor.MaxDimensionPx (1280, el default para el resto de
        // módulos) — una foto de soporte TI no necesita más detalle que esto, y mantiene el
        // base64 resultante pequeño sin importar qué tan pesada sea la foto original.
        private const int FotoMaxDimensionPx = 200;

        private readonly MyDbContext _dbContext;
        private readonly IEmailService _emailService;
        private readonly ICitaTIService _citaTIService;
        private readonly ILogger<CasoTIService> _logger;

        public CasoTIService(MyDbContext dbContext, IEmailService emailService, ICitaTIService citaTIService, ILogger<CasoTIService> logger)
        {
            _dbContext = dbContext;
            _emailService = emailService;
            _citaTIService = citaTIService;
            _logger = logger;
        }

        public async Task<int> CreateAsync(CasoTICreateViewModel vm, int actingUserSystemId, int actingUsersId, string actingUserRole, Func<int, string>? buildCaseUrl = null, CancellationToken ct = default)
        {
            int personaUserId;

            // Nunca confiar en lo que mande el cliente: un Colaborador solo puede registrar
            // casos sobre sí mismo.
            if (actingUserRole == AuthBootstrapper.ColaboradorRoleName)
            {
                personaUserId = actingUsersId;
            }
            else
            {
                if (!vm.PersonaUserId.HasValue)
                {
                    throw new InvalidOperationException("Selecciona la persona que recibió el soporte.");
                }

                personaUserId = vm.PersonaUserId.Value;
            }

            var persona = await _dbContext.Users
                .Include(u => u.Area)
                .SingleOrDefaultAsync(u => u.Id == personaUserId, ct)
                ?? throw new InvalidOperationException("Persona no encontrada.");

            var tipoCaso = await _dbContext.TiposCaso.SingleOrDefaultAsync(t => t.Id == vm.TipoCasoId, ct)
                ?? throw new InvalidOperationException("Tipo de caso inválido.");

            var caso = new CasoTI
            {
                // UX-10: la fecha nunca viene del cliente — siempre es el día en que se crea el
                // caso, igual que CreatedAtUtc abajo (mismo instante).
                Fecha = DateOnly.FromDateTime(DateTime.Now),
                Asunto = vm.Asunto,
                // Todo caso nace sin técnico asignado, sin importar quién lo crea — queda
                // asignado a quien lo resuelva (ver ResolveAsync), para que cualquier
                // técnico/admin pueda entrar y resolverlo.
                TecnicoUserSystemId = null,
                PersonaUserId = persona.Id,
                AreaSnapshot = persona.Area?.Name,
                TipoCasoId = vm.TipoCasoId,
                Notas = vm.Notas,
                Estado = CasoTIEstado.Abierto,
                CreatedAtUtc = DateTime.UtcNow
            };

            if (vm.Foto is { Length: > 0 })
            {
                if (vm.Foto.Length > MaxFotoUploadBytes)
                {
                    throw new InvalidOperationException("La foto no debe superar los 2 MB.");
                }

                using var memoryStream = new MemoryStream();
                await vm.Foto.CopyToAsync(memoryStream, ct);
                var (processedBytes, contentType) = PhotoProcessor.Process(memoryStream.ToArray(), FotoMaxDimensionPx);

                caso.FotoBase64 = Convert.ToBase64String(processedBytes);
                caso.FotoContentType = contentType;
            }

            if (vm.CitaFechaHora.HasValue)
            {
                // Camino opcional del toggle de agenda — deliberadamente sin validar
                // tipoCaso.RequiereAgendarCita, ya que este flujo es independiente del catálogo y
                // está disponible para cualquier tipo de caso.
                var fechaHora = vm.CitaFechaHora.Value;
                if (fechaHora <= DateTime.Now)
                {
                    throw new InvalidOperationException("No puedes agendar una cita en el pasado.");
                }

                if (!AppointmentScheduleRules.IsValidSlotStart(fechaHora))
                {
                    throw new InvalidOperationException("Selecciona un horario válido dentro del horario de atención (lunes a viernes, 8:30 a 16:30, excepto el almuerzo de 12:30 a 14:00).");
                }

                var strategy = _dbContext.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async () =>
                {
                    await using var transaction = await _dbContext.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);

                    _dbContext.CasosTI.Add(caso);
                    await _dbContext.SaveChangesAsync(ct);

                    // Si el slot ya fue tomado por otro colaborador entre que se abrió el modal y
                    // este submit, esto lanza y revierte TODA la transacción — el CasoTI recién
                    // insertado también se descarta, para no dejar un caso creado a medias sin su
                    // cita (ver CasoTIController.Create, que re-renderiza el formulario con el
                    // error). Nota: el proveedor InMemory usado en los tests no revierte un
                    // SaveChangesAsync ya ejecutado antes de un throw posterior en la misma
                    // transacción — contra SQL Server real sí lo hace.
                    await _citaTIService.ScheduleWithinTransactionAsync(caso.Id, fechaHora, actingUserSystemId, ct);

                    await transaction.CommitAsync(ct);
                });
            }
            else
            {
                _dbContext.CasosTI.Add(caso);
                await _dbContext.SaveChangesAsync(ct);
            }

            // UX-09: notificar a los técnicos es un aviso best-effort, no un requisito para que el
            // caso quede creado — a diferencia de ResolveAsync/CreateUserWithLoginAsync (donde el
            // correo es la razón de ser de la operación), aquí un SMTP caído o un técnico con
            // correo inválido no debe bloquear a quien está reportando un problema real.
            await NotifyTecnicosAsync(caso, persona, tipoCaso.Nombre, buildCaseUrl, ct);
            await NotifyColaboradorCaseCreatedAsync(caso, persona, tipoCaso.Nombre, buildCaseUrl, ct);

            if (vm.CitaFechaHora.HasValue)
            {
                await _citaTIService.NotifyCitaScheduledAsync(caso.Id, buildCaseUrl, ct);
            }

            return caso.Id;
        }

        private async Task NotifyTecnicosAsync(CasoTI caso, Users persona, string tipoCasoNombre, Func<int, string>? buildCaseUrl, CancellationToken ct)
        {
            var tecnicos = await _dbContext.UserSystems
                .Include(us => us.User)
                .Where(us => us.Rol.Name == AuthBootstrapper.TecnicoSistemasRoleName && us.User.Activo)
                .ToListAsync(ct);

            var personaNombre = $"{persona.Name} {persona.LastName}";
            var body = BuildNewCaseEmailBody(caso.Asunto ?? "(sin asunto)", personaNombre, tipoCasoNombre, buildCaseUrl?.Invoke(caso.Id));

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
                        "Nuevo caso de soporte TI registrado",
                        body,
                        Array.Empty<EmailAttachment>(),
                        ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo notificar el caso {CasoId} al técnico {TecnicoEmail}.", caso.Id, tecnico.User.Email);
                }
            }
        }

        private static string BuildNewCaseEmailBody(string asunto, string personaNombre, string tipoCasoNombre, string? caseUrl)
        {
            var enlace = caseUrl is null ? "" : $"""<p><a href="{caseUrl}">Ver el caso</a></p>""";
            return $"""
                <p>Se registró un nuevo caso de soporte TI:</p>
                <p><strong>Asunto:</strong> {asunto}<br/>
                <strong>Persona:</strong> {personaNombre}<br/>
                <strong>Tipo:</strong> {tipoCasoNombre}</p>
                {enlace}
                """;
        }

        // Confirmación best-effort al dueño del caso (persona atendida) de que quedó registrado —
        // mismo criterio que NotifyTecnicosAsync: un SMTP caído o un correo inválido no debe
        // bloquear la creación. Se envía sin importar quién creó el caso (el propio Colaborador o
        // un Técnico/Admin en su nombre).
        private async Task NotifyColaboradorCaseCreatedAsync(CasoTI caso, Users persona, string tipoCasoNombre, Func<int, string>? buildCaseUrl, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(persona.Email))
            {
                return;
            }

            try
            {
                var personaNombre = $"{persona.Name} {persona.LastName}";
                var body = BuildCaseCreatedColaboradorEmailBody(personaNombre, caso.Asunto ?? "(sin asunto)", tipoCasoNombre, buildCaseUrl?.Invoke(caso.Id));
                await _emailService.SendAsync(
                    persona.Email,
                    personaNombre,
                    "Registramos tu caso de soporte TI",
                    body,
                    Array.Empty<EmailAttachment>(),
                    ct);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo notificar al colaborador la creación del caso {CasoId}.", caso.Id);
            }
        }

        private static string BuildCaseCreatedColaboradorEmailBody(string personaNombre, string asunto, string tipoCasoNombre, string? caseUrl)
        {
            var enlace = caseUrl is null ? "" : $"""<p><a href="{caseUrl}">Ver el caso</a></p>""";
            return $"""
                <p>Hola {personaNombre},</p>
                <p>Registramos tu caso de soporte TI:</p>
                <p><strong>Asunto:</strong> {asunto}<br/>
                <strong>Tipo:</strong> {tipoCasoNombre}</p>
                <p>Te avisaremos cuando un técnico lo tome y cuando quede resuelto.</p>
                {enlace}
                """;
        }

        public async Task<CasoTIDetailViewModel?> GetDetailAsync(int id, int actingUserSystemId, int actingUsersId, string actingUserRole, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI
                .Include(c => c.Tecnico).ThenInclude(t => t!.User)
                .Include(c => c.Persona)
                .Include(c => c.TipoCaso)
                .SingleOrDefaultAsync(c => c.Id == id, ct);

            if (caso is null)
            {
                return null;
            }

            // Un Colaborador no puede ver el detalle de un caso ajeno, aunque conozca el id.
            if (!CasoTIAccessRules.CanAccessCaso(caso, actingUsersId, actingUserRole))
            {
                return null;
            }

            var isAdminOrTecnico = actingUserRole == AuthBootstrapper.AdministradorRoleName || actingUserRole == AuthBootstrapper.TecnicoSistemasRoleName;

            var canResolve = isAdminOrTecnico &&
                (caso.Estado == CasoTIEstado.Abierto || caso.Estado == CasoTIEstado.EnProgreso);

            var canDelete = caso.Estado == CasoTIEstado.Abierto &&
                actingUserRole == AuthBootstrapper.ColaboradorRoleName && caso.PersonaUserId == actingUsersId;

            var canTake = isAdminOrTecnico && caso.Estado == CasoTIEstado.Abierto;

            var isOwningColaborador = actingUserRole == AuthBootstrapper.ColaboradorRoleName && caso.PersonaUserId == actingUsersId;
            var canAddUpdate = (isAdminOrTecnico || isOwningColaborador) && caso.Estado != CasoTIEstado.Resuelto;

            var citaActiva = await _dbContext.CitasTI
                .Where(c => c.CasoTIId == caso.Id && c.Estado == CitaTIEstado.Programada)
                .Select(c => new CitaTIResumenViewModel { Id = c.Id, FechaHora = c.FechaHora })
                .SingleOrDefaultAsync(ct);

            var updates = await _dbContext.CasoTIUpdates
                .Where(u => u.CasoTIId == caso.Id)
                .Include(u => u.AuthorUserSystem).ThenInclude(us => us.User)
                .OrderBy(u => u.CreatedAtUtc)
                .Select(u => new CasoTIUpdateViewModel
                {
                    AuthorNombre = $"{u.AuthorUserSystem.User.Name} {u.AuthorUserSystem.User.LastName}",
                    CreatedAtUtc = u.CreatedAtUtc,
                    Mensaje = u.Mensaje
                })
                .ToListAsync(ct);

            return new CasoTIDetailViewModel
            {
                Id = caso.Id,
                Fecha = caso.Fecha,
                CreatedAtUtc = caso.CreatedAtUtc,
                Asunto = caso.Asunto ?? "-",
                TecnicoUserSystemId = caso.TecnicoUserSystemId,
                TecnicoNombre = caso.Tecnico is null ? "Sin asignar" : $"{caso.Tecnico.User.Name} {caso.Tecnico.User.LastName}",
                PersonaNombre = $"{caso.Persona.Name} {caso.Persona.LastName}",
                AreaSnapshot = caso.AreaSnapshot,
                TipoCasoNombre = caso.TipoCaso.Nombre,
                Notas = caso.Notas,
                Estado = caso.Estado,
                ResolvedAtUtc = caso.ResolvedAtUtc,
                CanResolve = canResolve,
                CanDelete = canDelete,
                CanTake = canTake,
                CanAddUpdate = canAddUpdate,
                Updates = updates,
                TieneFoto = caso.FotoBase64 is not null,
                RequiereAgendarCita = caso.TipoCaso.RequiereAgendarCita,
                CitaActiva = citaActiva
            };
        }

        public async Task<List<CasoTIListItemViewModel>> GetIndexAsync(
            int actingUserSystemId, int actingUsersId, string actingUserRole, CasoTIIndexFilterViewModel filter, CancellationToken ct = default)
        {
            var query = ApplyRoleScope(
                _dbContext.CasosTI
                    .Include(c => c.Tecnico).ThenInclude(t => t!.User)
                    .Include(c => c.Persona)
                    .Include(c => c.TipoCaso),
                actingUserSystemId, actingUsersId, actingUserRole, filter.TecnicoUserSystemId);

            if (filter.FechaDesde.HasValue)
            {
                query = query.Where(c => c.Fecha >= filter.FechaDesde.Value);
            }

            if (filter.FechaHasta.HasValue)
            {
                query = query.Where(c => c.Fecha <= filter.FechaHasta.Value);
            }

            if (filter.Estado.HasValue)
            {
                query = query.Where(c => c.Estado == filter.Estado.Value);
            }

            if (filter.TipoCasoId.HasValue)
            {
                query = query.Where(c => c.TipoCasoId == filter.TipoCasoId.Value);
            }

            // Se ordena por CreatedAtUtc (no Fecha): Fecha ahora siempre es "hoy" para un caso
            // recién creado, así que ya no distingue entre varios casos del mismo día — el
            // timestamp exacto sí lo hace, y es lo que le permite a un técnico/admin priorizar
            // visualmente por antigüedad.
            var casos = await query
                .OrderByDescending(c => c.CreatedAtUtc)
                .ThenByDescending(c => c.Id)
                .ToListAsync(ct);

            // Búsqueda de texto insensible a mayúsculas, aplicada en memoria (igual criterio que
            // UserAdminController.Index) — las comparaciones de texto insensibles a mayúsculas no
            // se traducen de forma confiable a nivel de IQueryable en todos los proveedores de EF.
            if (!string.IsNullOrWhiteSpace(filter.Asunto))
            {
                casos = casos.Where(c => c.Asunto != null && c.Asunto.Contains(filter.Asunto, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (!string.IsNullOrWhiteSpace(filter.PersonaNombre))
            {
                casos = casos.Where(c =>
                    c.Persona.Name.Contains(filter.PersonaNombre, StringComparison.OrdinalIgnoreCase) ||
                    c.Persona.LastName.Contains(filter.PersonaNombre, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return casos.Select(c => new CasoTIListItemViewModel
            {
                Id = c.Id,
                Fecha = c.Fecha,
                CreatedAtUtc = c.CreatedAtUtc,
                Asunto = c.Asunto ?? "-",
                TecnicoNombre = c.Tecnico is null ? "Sin asignar" : $"{c.Tecnico.User.Name} {c.Tecnico.User.LastName}",
                PersonaNombre = $"{c.Persona.Name} {c.Persona.LastName}",
                AreaSnapshot = c.AreaSnapshot,
                TipoCasoNombre = c.TipoCaso.Nombre,
                Estado = c.Estado,
                CanDelete = c.Estado == CasoTIEstado.Abierto
                    && actingUserRole == AuthBootstrapper.ColaboradorRoleName && c.PersonaUserId == actingUsersId
            }).ToList();
        }

        public async Task ResolveAsync(int casoId, string notasFinal, int actingUserSystemId, string actingUserRole, Func<Guid, string> buildRatingUrl, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI
                .Include(c => c.Persona)
                .SingleOrDefaultAsync(c => c.Id == casoId, ct)
                ?? throw new InvalidOperationException("El caso no existe.");

            if (caso.Estado == CasoTIEstado.Resuelto)
            {
                throw new InvalidOperationException("Este caso ya fue resuelto.");
            }

            if (string.IsNullOrWhiteSpace(notasFinal))
            {
                throw new InvalidOperationException("Debes ingresar las notas de resolución.");
            }

            if (string.IsNullOrWhiteSpace(caso.Persona.Email))
            {
                throw new InvalidOperationException("La persona atendida no tiene un correo válido registrado.");
            }

            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

                var token = Guid.NewGuid();
                var personaNombre = $"{caso.Persona.Name} {caso.Persona.LastName}";
                var body = BuildResolutionEmailBody(personaNombre, notasFinal, buildRatingUrl(token));

                // El correo se envía antes de mutar/guardar: si falla, no queda nada para
                // revertir y el caso permanece Abierto sin token (ver CompleteAndSendAsync
                // en MaintenanceCampaignService, mismo criterio).
                await _emailService.SendAsync(
                    caso.Persona.Email,
                    personaNombre,
                    "Tu caso de soporte TI fue resuelto",
                    body,
                    Array.Empty<EmailAttachment>(),
                    ct);

                caso.Notas = notasFinal;
                caso.Estado = CasoTIEstado.Resuelto;
                caso.ResolvedAtUtc = DateTime.UtcNow;
                caso.RatingToken = token;
                // Cualquier técnico/admin que resuelva un caso (propio o ajeno) queda asignado
                // como su técnico — "auto-asignación al que resuelve", sin dropdown de selección.
                caso.TecnicoUserSystemId = actingUserSystemId;
                await _dbContext.SaveChangesAsync(ct);

                await transaction.CommitAsync(ct);
            });
        }

        public async Task DeleteAsync(int casoId, int actingUsersId, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI.SingleOrDefaultAsync(c => c.Id == casoId, ct)
                ?? throw new InvalidOperationException("El caso no existe.");

            if (caso.PersonaUserId != actingUsersId)
            {
                throw new InvalidOperationException("No puedes eliminar un caso que no es tuyo.");
            }

            if (caso.Estado != CasoTIEstado.Abierto)
            {
                throw new InvalidOperationException("No se puede eliminar un caso ya resuelto.");
            }

            // La foto vive en base64 dentro de la misma fila (ver CasoTI.FotoBase64) — borrar el
            // caso ya la borra, no hace falta limpieza aparte en disco como en Desktop/Peripheral.
            _dbContext.CasosTI.Remove(caso);
            await _dbContext.SaveChangesAsync(ct);
        }

        public async Task TakeAsync(int casoId, int actingUserSystemId, string actingUserRole, Func<int, string>? buildCaseUrl = null, CancellationToken ct = default)
        {
            // "Tomar caso" es una acción explícita y separada de postear una actualización — solo
            // Admin/Técnico puede ejecutarla, y solo mientras el caso siga sin asignar.
            if (actingUserRole != AuthBootstrapper.AdministradorRoleName && actingUserRole != AuthBootstrapper.TecnicoSistemasRoleName)
            {
                throw new InvalidOperationException("No tienes permiso para tomar este caso.");
            }

            var caso = await _dbContext.CasosTI
                .Include(c => c.Persona)
                .SingleOrDefaultAsync(c => c.Id == casoId, ct)
                ?? throw new InvalidOperationException("El caso no existe.");

            if (caso.Estado != CasoTIEstado.Abierto)
            {
                throw new InvalidOperationException("Este caso ya fue tomado o resuelto.");
            }

            caso.TecnicoUserSystemId = actingUserSystemId;
            caso.Estado = CasoTIEstado.EnProgreso;
            await _dbContext.SaveChangesAsync(ct);

            // Aviso best-effort al colaborador — igual criterio que NotifyTecnicosAsync: un fallo
            // de correo no debe revertir ni bloquear que el técnico quede asignado al caso.
            if (!string.IsNullOrWhiteSpace(caso.Persona.Email))
            {
                try
                {
                    var personaNombre = $"{caso.Persona.Name} {caso.Persona.LastName}";
                    var body = BuildCaseTakenEmailBody(personaNombre, buildCaseUrl?.Invoke(caso.Id));
                    await _emailService.SendAsync(
                        caso.Persona.Email, personaNombre, "Tu caso de soporte TI está siendo atendido",
                        body, Array.Empty<EmailAttachment>(), ct);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "No se pudo notificar al colaborador que el caso {CasoId} fue tomado.", caso.Id);
                }
            }
        }

        public async Task AddUpdateAsync(
            int casoId, string mensaje, int actingUserSystemId, int actingUsersId, string actingUserRole,
            Func<int, string>? buildCaseUrl = null, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(mensaje))
            {
                throw new InvalidOperationException("Debes ingresar un mensaje para la actualización.");
            }

            var caso = await _dbContext.CasosTI
                .Include(c => c.Persona)
                .Include(c => c.Tecnico).ThenInclude(t => t!.User)
                .SingleOrDefaultAsync(c => c.Id == casoId, ct)
                ?? throw new InvalidOperationException("El caso no existe.");

            var isAdminOrTecnico = actingUserRole == AuthBootstrapper.AdministradorRoleName || actingUserRole == AuthBootstrapper.TecnicoSistemasRoleName;
            var isOwningColaborador = actingUserRole == AuthBootstrapper.ColaboradorRoleName && caso.PersonaUserId == actingUsersId;

            if (!isAdminOrTecnico && !isOwningColaborador)
            {
                throw new InvalidOperationException("No tienes permiso para agregar una actualización a este caso.");
            }

            if (caso.Estado == CasoTIEstado.Resuelto)
            {
                throw new InvalidOperationException("Este caso ya está resuelto, no se pueden agregar más actualizaciones.");
            }

            _dbContext.CasoTIUpdates.Add(new CasoTIUpdate
            {
                CasoTIId = caso.Id,
                AuthorUserSystemId = actingUserSystemId,
                Mensaje = mensaje,
                CreatedAtUtc = DateTime.UtcNow
            });
            await _dbContext.SaveChangesAsync(ct);

            // Aviso best-effort a la otra parte: si lo postea el técnico/admin se avisa al
            // colaborador; si lo postea el colaborador se avisa al técnico asignado (si todavía
            // no hay uno, se omite sin error — mismo criterio que NotifyTecnicosAsync).
            try
            {
                if (isAdminOrTecnico)
                {
                    if (!string.IsNullOrWhiteSpace(caso.Persona.Email))
                    {
                        var personaNombre = $"{caso.Persona.Name} {caso.Persona.LastName}";
                        var body = BuildUpdatePostedEmailBody(personaNombre, mensaje, buildCaseUrl?.Invoke(caso.Id));
                        await _emailService.SendAsync(
                            caso.Persona.Email, personaNombre, "Nueva actualización en tu caso de soporte TI",
                            body, Array.Empty<EmailAttachment>(), ct);
                    }
                }
                else if (caso.Tecnico is not null && !string.IsNullOrWhiteSpace(caso.Tecnico.User.Email))
                {
                    var tecnicoNombre = $"{caso.Tecnico.User.Name} {caso.Tecnico.User.LastName}";
                    var body = BuildUpdatePostedEmailBody(tecnicoNombre, mensaje, buildCaseUrl?.Invoke(caso.Id));
                    await _emailService.SendAsync(
                        caso.Tecnico.User.Email, tecnicoNombre, "Nueva actualización en un caso de soporte TI",
                        body, Array.Empty<EmailAttachment>(), ct);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo notificar la actualización del caso {CasoId}.", caso.Id);
            }
        }

        public async Task<(byte[] Content, string ContentType)?> GetFotoAsync(
            int casoId, int actingUserSystemId, int actingUsersId, string actingUserRole, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI.SingleOrDefaultAsync(c => c.Id == casoId, ct);

            // Deliberadamente sin distinguir "no existe" de "no autorizado" ni "sin foto" —
            // mismo criterio que GetDetailAsync, para no filtrar existencia de casos ajenos.
            if (caso is null || caso.FotoBase64 is null || !CasoTIAccessRules.CanAccessCaso(caso, actingUsersId, actingUserRole))
            {
                return null;
            }

            return (Convert.FromBase64String(caso.FotoBase64), caso.FotoContentType ?? "application/octet-stream");
        }

        public async Task<CasoTIRatingPromptViewModel?> GetRatingPromptAsync(Guid token, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI.SingleOrDefaultAsync(c => c.RatingToken == token, ct);
            if (caso is null)
            {
                return null;
            }

            return new CasoTIRatingPromptViewModel
            {
                Token = token,
                AlreadySubmitted = caso.RatingSubmittedAtUtc is not null,
                Notas = caso.Notas,
                RatingValue = caso.RatingValue,
                RatingComment = caso.RatingComment
            };
        }

        public async Task<CasoTIRatingSubmitResult> SubmitRatingAsync(Guid token, int rating, string? comment, CancellationToken ct = default)
        {
            var caso = await _dbContext.CasosTI.SingleOrDefaultAsync(c => c.RatingToken == token, ct);
            if (caso is null)
            {
                return CasoTIRatingSubmitResult.TokenNotFound;
            }

            if (caso.RatingSubmittedAtUtc is not null)
            {
                return CasoTIRatingSubmitResult.AlreadySubmitted;
            }

            caso.RatingValue = rating;
            caso.RatingComment = comment;
            caso.RatingSubmittedAtUtc = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync(ct);

            return CasoTIRatingSubmitResult.Ok;
        }

        public async Task<CasoTIStatsViewModel> GetStatsAsync(
            int actingUserSystemId, int actingUsersId, string actingUserRole, int? tecnicoFilterUserSystemId,
            CasoTIGranularidad granularidad, int? mes, int? anio, CancellationToken ct = default)
        {
            var query = ApplyRoleScope(_dbContext.CasosTI.Include(c => c.TipoCaso), actingUserSystemId, actingUsersId, actingUserRole, tecnicoFilterUserSystemId);

            if (anio.HasValue)
            {
                query = query.Where(c => c.Fecha.Year == anio.Value);
            }

            if (mes.HasValue)
            {
                query = query.Where(c => c.Fecha.Month == mes.Value);
            }

            var casos = await query
                .Select(c => new { c.Id, c.Fecha, TipoCasoNombre = c.TipoCaso.Nombre, c.CreatedAtUtc, c.ResolvedAtUtc })
                .ToListAsync(ct);

            var citaInicioPorCaso = await GetCitaInicioPorCasoAsync(casos.Select(c => c.Id), ct);

            var vm = new CasoTIStatsViewModel
            {
                Granularidad = granularidad,
                Mes = mes,
                Anio = anio,
                BarChart = BuildBarChart(casos.Select(c => c.Fecha).ToList(), granularidad),
                PieChart = new CasoTIChartDataViewModel()
            };

            var pieGroups = casos
                .GroupBy(c => c.TipoCasoNombre)
                .Select(g =>
                {
                    var resueltos = g.Where(c => c.ResolvedAtUtc.HasValue).ToList();
                    double? avgMinutos = resueltos.Count > 0
                        ? resueltos.Average(c => Math.Max(0, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(
                            citaInicioPorCaso.TryGetValue(c.Id, out var citaFecha) ? citaFecha : c.CreatedAtUtc,
                            c.ResolvedAtUtc!.Value)))
                        : null;
                    return new { Tipo = g.Key, Count = g.Count(), AvgMinutos = avgMinutos };
                })
                .OrderByDescending(g => g.Count)
                .ToList();

            vm.PieChart.Labels = pieGroups.Select(g => g.Tipo).ToList();
            vm.PieChart.Values = pieGroups.Select(g => g.Count).ToList();
            vm.PieColors = pieGroups.Select((_, i) => PiePalette[i % PiePalette.Length]).ToList();
            vm.PieAvgResolutionLabels = pieGroups.Select(g => FormatDuracion(g.AvgMinutos)).ToList();

            return vm;
        }

        public async Task<CasoTIRatingsViewModel> GetRatingsAsync(int actingUserSystemId, int actingUsersId, string actingUserRole, int? tecnicoFilterUserSystemId, CancellationToken ct = default)
        {
            // Estado == Resuelto como defensa adicional explícita: en la práctica solo los
            // casos resueltos tienen RatingToken/RatingValue (y TecnicoUserSystemId asignado),
            // pero un Auditor nunca debe depender implícitamente de eso para quedar protegido.
            var query = ApplyRoleScope(
                _dbContext.CasosTI.Include(c => c.Tecnico).ThenInclude(t => t!.User).Include(c => c.Persona).Include(c => c.TipoCaso),
                actingUserSystemId, actingUsersId, actingUserRole, tecnicoFilterUserSystemId)
                .Where(c => c.Estado == CasoTIEstado.Resuelto);

            var casos = await query.ToListAsync(ct);
            var citaInicioPorCaso = await GetCitaInicioPorCasoAsync(casos.Select(c => c.Id), ct);

            var tecnicoGroups = casos
                .Where(c => c.TecnicoUserSystemId.HasValue)
                .GroupBy(c => c.TecnicoUserSystemId!.Value)
                .ToList();

            var resumen = tecnicoGroups
                .Select(g =>
                {
                    var calificados = g.Where(c => c.RatingValue.HasValue).ToList();
                    var resueltosConTiempo = g.Where(c => c.ResolvedAtUtc.HasValue)
                        .Select(c => Math.Max(0, CasoTIBusinessHoursCalculator.BusinessMinutesBetween(
                            citaInicioPorCaso.TryGetValue(c.Id, out var citaFecha) ? citaFecha : c.CreatedAtUtc,
                            c.ResolvedAtUtc!.Value)))
                        .ToList();
                    double? avgMinutos = resueltosConTiempo.Count > 0 ? resueltosConTiempo.Average() : null;
                    return new CasoTITecnicoRatingSummary
                    {
                        TecnicoUserSystemId = g.Key,
                        TecnicoNombre = $"{g.First().Tecnico!.User.Name} {g.First().Tecnico!.User.LastName}",
                        Promedio = calificados.Count > 0 ? calificados.Average(c => c.RatingValue!.Value) : null,
                        CantidadCalificados = calificados.Count,
                        TiempoPromedioResolucionMinutos = avgMinutos,
                        TiempoPromedioResolucionLabel = FormatDuracion(avgMinutos)
                    };
                })
                .OrderBy(r => r.TecnicoNombre)
                .ToList();

            // Barras apiladas: por cada tipo de caso (eje X), cuántos resolvió cada técnico.
            var tipoLabels = casos
                .GroupBy(c => c.TipoCaso.Nombre)
                .Select(g => new { Tipo = g.Key, Count = g.Count() })
                .OrderByDescending(g => g.Count)
                .Select(g => g.Tipo)
                .ToList();

            var resueltosPorTipoYTecnico = new CasoTIStackedChartViewModel { Labels = tipoLabels };
            for (var i = 0; i < tecnicoGroups.Count; i++)
            {
                var g = tecnicoGroups[i];
                resueltosPorTipoYTecnico.Series.Add(new CasoTIChartSeries
                {
                    Label = $"{g.First().Tecnico!.User.Name} {g.First().Tecnico!.User.LastName}",
                    Values = tipoLabels.Select(tipo => g.Count(c => c.TipoCaso.Nombre == tipo)).ToList(),
                    Color = PiePalette[i % PiePalette.Length]
                });
            }

            var tiempoPromedioPorTecnicoChart = new CasoTIChartDataViewModel
            {
                Labels = resumen.Select(r => r.TecnicoNombre).ToList(),
                Values = resumen.Select(r => (int)Math.Round(r.TiempoPromedioResolucionMinutos ?? 0)).ToList()
            };
            var tiempoPromedioPorTecnicoLabels = resumen.Select(r => r.TiempoPromedioResolucionLabel).ToList();

            var comentarios = casos
                .Where(c => c.RatingValue.HasValue)
                .OrderByDescending(c => c.RatingSubmittedAtUtc)
                .Take(50)
                .Select(c => new CasoTIRatingDetailRow
                {
                    CasoId = c.Id,
                    Fecha = c.Fecha,
                    TecnicoNombre = c.Tecnico is null ? "Sin asignar" : $"{c.Tecnico.User.Name} {c.Tecnico.User.LastName}",
                    PersonaNombre = $"{c.Persona.Name} {c.Persona.LastName}",
                    RatingValue = c.RatingValue!.Value,
                    RatingComment = c.RatingComment
                })
                .ToList();

            return new CasoTIRatingsViewModel
            {
                Resumen = resumen,
                Comentarios = comentarios,
                ResueltosPorTipoYTecnico = resueltosPorTipoYTecnico,
                TiempoPromedioPorTecnicoChart = tiempoPromedioPorTecnicoChart,
                TiempoPromedioPorTecnicoLabels = tiempoPromedioPorTecnicoLabels
            };
        }

        private static readonly string[] PiePalette =
        {
            "#2c67e5", "#16a34a", "#d97706", "#7c3aed", "#dc2626", "#0891b2", "#be185d", "#65a30d"
        };

        private static readonly string[] DiasSemana = { "Lunes", "Martes", "Miércoles", "Jueves", "Viernes", "Sábado", "Domingo" };
        private static readonly string[] MesesAbrev = { "ene", "feb", "mar", "abr", "may", "jun", "jul", "ago", "sep", "oct", "nov", "dic" };

        // Formato legible de una duración en minutos, usado para anotar el tiempo promedio de
        // resolución en las gráficas (torta por tipo, barras por técnico). "-" cuando no hay
        // ningún caso resuelto todavía sobre el que promediar.
        private static string FormatDuracion(double? minutos)
        {
            if (!minutos.HasValue)
            {
                return "-";
            }

            var m = minutos.Value;
            if (m < 60)
            {
                return $"{Math.Round(m)} min";
            }

            if (m < 1440)
            {
                return $"{(int)(m / 60)}h {Math.Round(m % 60)}m";
            }

            return $"{(int)(m / 1440)}d {(int)(m % 1440 / 60)}h";
        }

        private static CasoTIChartDataViewModel BuildBarChart(List<DateOnly> fechas, CasoTIGranularidad granularidad)
        {
            switch (granularidad)
            {
                case CasoTIGranularidad.DiaSemana:
                {
                    var counts = new int[7];
                    foreach (var fecha in fechas)
                    {
                        var index = ((int)fecha.DayOfWeek + 6) % 7; // Monday=0 ... Sunday=6
                        counts[index]++;
                    }

                    return new CasoTIChartDataViewModel
                    {
                        Labels = DiasSemana.ToList(),
                        Values = counts.ToList()
                    };
                }

                case CasoTIGranularidad.Semana:
                {
                    var grupos = fechas
                        .Select(f => new { f, Semana = System.Globalization.ISOWeek.GetWeekOfYear(f.ToDateTime(TimeOnly.MinValue)), Anio = System.Globalization.ISOWeek.GetYear(f.ToDateTime(TimeOnly.MinValue)) })
                        .GroupBy(x => (x.Anio, x.Semana))
                        .OrderBy(g => g.Key.Anio).ThenBy(g => g.Key.Semana)
                        .Select(g => new { Label = $"Sem {g.Key.Semana} ({g.Key.Anio})", Count = g.Count() })
                        .ToList();

                    return new CasoTIChartDataViewModel
                    {
                        Labels = grupos.Select(g => g.Label).ToList(),
                        Values = grupos.Select(g => g.Count).ToList()
                    };
                }

                case CasoTIGranularidad.Mes:
                {
                    var grupos = fechas
                        .GroupBy(f => (f.Year, f.Month))
                        .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                        .Select(g => new { Label = $"{MesesAbrev[g.Key.Month - 1]} {g.Key.Year}", Count = g.Count() })
                        .ToList();

                    return new CasoTIChartDataViewModel
                    {
                        Labels = grupos.Select(g => g.Label).ToList(),
                        Values = grupos.Select(g => g.Count).ToList()
                    };
                }

                default: // FechaEspecifica
                {
                    var grupos = fechas
                        .GroupBy(f => f)
                        .OrderBy(g => g.Key)
                        .Select(g => new { Label = g.Key.ToString("dd/MM/yyyy"), Count = g.Count() })
                        .ToList();

                    return new CasoTIChartDataViewModel
                    {
                        Labels = grupos.Select(g => g.Label).ToList(),
                        Values = grupos.Select(g => g.Count).ToList()
                    };
                }
            }
        }

        // Diccionario CasoTIId -> FechaHora de la cita Programada (si la hay), usado para que las
        // estadísticas de tiempo de resolución arranquen desde la hora pactada en vez de
        // CreatedAtUtc cuando el colaborador agendó cita. Una sola query, sin N+1 (mismo truco que
        // "latestAssignationIdByDesktop" en UserAdminService). Solo contiene Estado==Programada,
        // así que una cita cancelada sin reprogramar cae de vuelta a CreatedAtUtc automáticamente
        // — "sigue el flujo normal" cuando no hay cita activa. El Math.Max(0, ...) en los
        // callers cubre el caso borde de que el caso se resuelva antes de la hora pactada (una
        // duración negativa no representa nada útil y distorsionaría el promedio más que contarla
        // como 0).
        private async Task<Dictionary<int, DateTime>> GetCitaInicioPorCasoAsync(IEnumerable<int> casoIds, CancellationToken ct)
        {
            var ids = casoIds.ToList();
            return await _dbContext.CitasTI
                .Where(c => c.Estado == CitaTIEstado.Programada && ids.Contains(c.CasoTIId))
                .ToDictionaryAsync(c => c.CasoTIId, c => c.FechaHora, ct);
        }

        private static IQueryable<CasoTI> ApplyRoleScope(IQueryable<CasoTI> query, int actingUserSystemId, int actingUsersId, string actingUserRole, int? tecnicoFilterUserSystemId)
        {
            if (actingUserRole == AuthBootstrapper.ColaboradorRoleName)
            {
                return query.Where(c => c.PersonaUserId == actingUsersId);
            }

            if (actingUserRole == AuthBootstrapper.AuditorRoleName)
            {
                return query.Where(c => c.Estado == CasoTIEstado.Resuelto);
            }

            // Técnico y Administrador comparten alcance: ven todos los casos, con filtro opcional.
            if (tecnicoFilterUserSystemId.HasValue)
            {
                return query.Where(c => c.TecnicoUserSystemId == tecnicoFilterUserSystemId.Value);
            }

            return query;
        }

        private static string BuildCaseTakenEmailBody(string personaNombre, string? caseUrl)
        {
            var enlace = caseUrl is null ? "" : $"""<p><a href="{caseUrl}">Ver el caso</a></p>""";
            return $"""
                <p>Hola {personaNombre},</p>
                <p>Un técnico de TI empezó a atender tu caso de soporte.</p>
                {enlace}
                """;
        }

        private static string BuildUpdatePostedEmailBody(string destinatarioNombre, string mensaje, string? caseUrl)
        {
            var enlace = caseUrl is null ? "" : $"""<p><a href="{caseUrl}">Ver el caso</a></p>""";
            return $"""
                <p>Hola {destinatarioNombre},</p>
                <p>Hay una nueva actualización en un caso de soporte TI:</p>
                <p>{mensaje}</p>
                {enlace}
                """;
        }

        private static string BuildResolutionEmailBody(string personaNombre, string notas, string ratingUrl)
        {
            return $"""
                <p>Hola {personaNombre},</p>
                <p>Tu caso de soporte TI fue resuelto. Estas son las notas de resolución:</p>
                <p>{notas}</p>
                <p>Nos gustaría conocer tu opinión sobre el soporte recibido:
                <a href="{ratingUrl}">califica tu experiencia aquí</a>.</p>
                <p>Gracias.</p>
                """;
        }
    }
}
