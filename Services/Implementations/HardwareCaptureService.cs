using Gestor_Equipos.Data;
using GestorEquipos.Models;
using GestorEquipos.Models.Catalogs;
using GestorEquipos.Models.ViewModels;
using GestorEquipos.Models.ViewModels.DesktopType;
using GestorEquipos.Models.ViewModels.HardwareCapture;
using Microsoft.EntityFrameworkCore;

namespace Gestor_Equipos.Services.Implementations
{
    public class HardwareCaptureService : IHardwareCaptureService
    {
        // Ventana de validez del token: desde que el técnico pulsa "Detectar Hardware" hasta que
        // el agente local postea los datos y el navegador los lee, todo ocurre en segundos — 10
        // minutos es generoso incluso si el técnico se demora en aceptar el diálogo del protocolo.
        private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(10);

        private readonly MyDbContext _dbContext;
        private readonly IDesktopTypeService _desktopTypeService;

        public HardwareCaptureService(MyDbContext dbContext, IDesktopTypeService desktopTypeService)
        {
            _dbContext = dbContext;
            _desktopTypeService = desktopTypeService;
        }

        public async Task<Guid> StartAsync(int actingUserSystemId, CancellationToken ct = default)
        {
            var session = new HardwareCaptureSession
            {
                Token = Guid.NewGuid(),
                GeneratedByUserSystemId = actingUserSystemId,
                CreatedAtUtc = DateTime.UtcNow
            };

            _dbContext.HardwareCaptureSessions.Add(session);
            await _dbContext.SaveChangesAsync(ct);

            return session.Token;
        }

        public async Task CaptureAsync(HardwareCapturePayload payload, CancellationToken ct = default)
        {
            // Nunca lanza: un token inválido/expirado/ya capturado, o un reintento de red del
            // agente, simplemente no hace nada — ver HardwareCaptureController.Captura.
            if (!Guid.TryParse(payload.Token, out var token))
            {
                return;
            }

            var session = await _dbContext.HardwareCaptureSessions
                .SingleOrDefaultAsync(h => h.Token == token, ct);

            if (session is null || session.CapturedAtUtc.HasValue || IsExpired(session))
            {
                return;
            }

            session.DetectedNombreEquipo = Truncate(payload.NombreEquipo, 50);
            session.DetectedTipoEquipo = Truncate(payload.TipoEquipo, 20);
            session.DetectedMarca = Truncate(payload.Marca, 100);
            session.DetectedModelo = Truncate(payload.Modelo, 100);
            session.DetectedSerial = Truncate(payload.Serial, 100);
            session.DetectedProcesador = Truncate(payload.Procesador, 200);
            session.DetectedMemoriaRamGB = payload.MemoriaRamBytes.HasValue
                ? (int)Math.Round(payload.MemoriaRamBytes.Value / 1024d / 1024d / 1024d)
                : null;
            session.DetectedMemoriaRamTipo = Truncate(MapRamType(payload.MemoriaRamTipoSmbios)?.ToString(), 10);
            session.DetectedAlmacenamientoGB = payload.AlmacenamientoTotalGB;
            session.DetectedAlmacenamientoMediaType = Truncate(payload.AlmacenamientoMediaType, 20);
            session.DetectedAlmacenamientoBusType = Truncate(payload.AlmacenamientoBusType, 20);
            session.DetectedSistemaOperativo = Truncate(payload.SistemaOperativo, 100);
            session.DetectedIPv4 = Truncate(payload.DireccionIPv4, 45);
            session.DetectedIPv4EsEstatica = payload.IpEsEstatica;
            session.CapturedAtUtc = DateTime.UtcNow;

            await _dbContext.SaveChangesAsync(ct);
        }

        public async Task<HardwareCaptureResultViewModel> GetResultAsync(Guid token, int actingUserSystemId, CancellationToken ct = default)
        {
            var session = await _dbContext.HardwareCaptureSessions
                .SingleOrDefaultAsync(h => h.Token == token, ct);

            // No distinguir "no existe" de "es de otro técnico" — mismo criterio que
            // CasoTIRatingController, para no filtrar si un token existe o a quién pertenece.
            if (session is null || session.GeneratedByUserSystemId != actingUserSystemId)
            {
                return new HardwareCaptureResultViewModel { Status = HardwareCaptureStatus.NoEncontrado };
            }

            if (IsExpired(session))
            {
                return new HardwareCaptureResultViewModel { Status = HardwareCaptureStatus.Expirado };
            }

            if (!session.CapturedAtUtc.HasValue)
            {
                return new HardwareCaptureResultViewModel { Status = HardwareCaptureStatus.Esperando };
            }

            var result = await ResolveMatchesAsync(session, ct);

            if (!session.ConsumedAtUtc.HasValue)
            {
                session.ConsumedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(ct);
            }

            return result;
        }

        private async Task<HardwareCaptureResultViewModel> ResolveMatchesAsync(HardwareCaptureSession session, CancellationToken ct)
        {
            var result = new HardwareCaptureResultViewModel { Status = HardwareCaptureStatus.Listo };
            var matched = 0;
            const int totalFields = 8; // NameDesktop, Serial, Processor, Disk, DesktopType, OSVersion, Ram, RamType

            if (!string.IsNullOrWhiteSpace(session.DetectedNombreEquipo))
            {
                result.NameDesktop = session.DetectedNombreEquipo.ToUpperInvariant();
                matched++;
            }

            if (!string.IsNullOrWhiteSpace(session.DetectedSerial))
            {
                result.Serial = session.DetectedSerial.Trim();
                matched++;
            }

            if (ProcessorCatalog.TryMatchDetected(session.DetectedProcesador, out var pBrand, out var pFamily, out var pSeries, out var pGen))
            {
                result.ProcessorBrand = pBrand;
                result.ProcessorFamily = pFamily;
                result.ProcessorSeries = pSeries;
                result.ProcessorGen = pGen;
                matched++;
            }

            if (DiskCatalog.TryMatchDetected(session.DetectedAlmacenamientoGB, session.DetectedAlmacenamientoMediaType, session.DetectedAlmacenamientoBusType, out var dType, out var dCapacity))
            {
                result.DiskType = string.IsNullOrEmpty(dType) ? null : dType;
                result.DiskCapacity = string.IsNullOrEmpty(dCapacity) ? null : dCapacity;
                matched++;
            }

            var desktopTypeMatch = await TryMatchDesktopTypeAsync(session.DetectedMarca, session.DetectedModelo, ct);
            if (desktopTypeMatch is not null)
            {
                result.DesktopTypeId = desktopTypeMatch.Id;
                result.DesktopTypeBrand = desktopTypeMatch.Brand;
                matched++;
            }
            else
            {
                var suggestion = BuildDesktopTypeSuggestion(session.DetectedMarca, session.DetectedModelo);
                if (suggestion.HasValue)
                {
                    result.SuggestedDesktopTypeBrand = suggestion.Value.Brand;
                    result.SuggestedDesktopTypeModel = suggestion.Value.Model;
                }
            }

            var osVersionId = await TryMatchOSVersionAsync(session.DetectedSistemaOperativo, ct);
            if (osVersionId.HasValue)
            {
                result.OSVersionId = osVersionId;
                matched++;
            }

            var ramId = await TryMatchRamAsync(session.DetectedMemoriaRamGB, ct);
            if (ramId.HasValue)
            {
                result.RamId = ramId;
                matched++;
            }

            if (Enum.TryParse<RamType>(session.DetectedMemoriaRamTipo, out var ramType))
            {
                result.RamType = ramType;
                matched++;
            }

            // Acción bonus condicional — no suma a "matched", ver comentario en el viewmodel.
            // Nunca se confía ciegamente en el string del agente: se valida formato antes de
            // ofrecerlo, mismo criterio que el resto del servicio.
            if (session.DetectedIPv4EsEstatica == true && RemoteConnectionValidation.IsValidIPv4(session.DetectedIPv4))
            {
                result.RemoteIPAddress = session.DetectedIPv4;
            }

            result.FieldsMatchedCount = matched;
            result.FieldsTotalCount = totalFields;
            return result;
        }

        public async Task<DesktopTypeQuickAddResultViewModel> CreateDesktopTypeFromCaptureAsync(
            Guid token, int actingUserSystemId, CancellationToken ct = default)
        {
            var session = await _dbContext.HardwareCaptureSessions
                .SingleOrDefaultAsync(h => h.Token == token, ct);

            // Mismo criterio que GetResultAsync: no distinguir "no existe" de "es de otro
            // técnico". A diferencia de GetResultAsync, deliberadamente SIN chequeo de
            // expiración — el dato ya detectado no caduca para este propósito, el técnico puede
            // tardar en decidir si agrega el fabricante al catálogo.
            if (session is null || session.GeneratedByUserSystemId != actingUserSystemId)
            {
                throw new InvalidOperationException("No se encontró la detección de hardware.");
            }

            var suggestion = BuildDesktopTypeSuggestion(session.DetectedMarca, session.DetectedModelo)
                ?? throw new InvalidOperationException("No se pudo determinar un fabricante reconocido para agregar al catálogo.");

            int desktopTypeId;
            try
            {
                desktopTypeId = await _desktopTypeService.CreateAsync(new DesktopTypeCreateViewModel
                {
                    Brand = suggestion.Brand,
                    Model = suggestion.Model
                });
            }
            catch (InvalidOperationException)
            {
                // Carrera: otro técnico agregó exactamente la misma Marca+Modelo mientras tanto.
                // No tiene sentido fallar por algo que en la práctica ya está resuelto — se busca
                // la fila ya existente y se usa esa.
                var existing = await _dbContext.DesktopTypes.SingleAsync(
                    t => t.Brand.ToLower() == suggestion.Brand.ToLower() && t.Model.ToLower() == suggestion.Model.ToLower(), ct);
                desktopTypeId = existing.Id;
            }

            return new DesktopTypeQuickAddResultViewModel
            {
                DesktopTypeId = desktopTypeId,
                Brand = suggestion.Brand,
                Model = suggestion.Model
            };
        }

        private static (string Brand, string Model)? BuildDesktopTypeSuggestion(string? marca, string? modelo)
        {
            var brand = ManufacturerNameCatalog.Normalize(marca);
            if (brand is null || string.IsNullOrWhiteSpace(modelo) || ManufacturerNameCatalog.IsPlaceholder(modelo))
            {
                return null;
            }

            return (brand, modelo.Trim());
        }

        // Siempre exige coincidencia de Modelo, nunca solo de Marca — antes, si una Marca tenía
        // una sola fila en el catálogo, se devolvía esa fila sin mirar el Modelo detectado, lo
        // que podía seleccionar un equipo totalmente distinto (confirmado con hardware real: un
        // Lenovo 82X7 quedó matcheado contra la única fila Lenovo existente, un modelo que no
        // tenía nada que ver). Mismo criterio "nunca adivinar mal" que el resto de la feature —
        // si el Modelo no calza, cae al camino de sugerencia de alta (BuildDesktopTypeSuggestion),
        // nunca a una fila equivocada.
        private async Task<DesktopType?> TryMatchDesktopTypeAsync(string? marca, string? modelo, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(marca) || string.IsNullOrWhiteSpace(modelo))
            {
                return null;
            }

            var candidates = await _dbContext.DesktopTypes.ToListAsync(ct);
            var brandMatches = candidates
                .Where(t => t.Brand.Contains(marca, StringComparison.OrdinalIgnoreCase) || marca.Contains(t.Brand, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (brandMatches.Count > 0)
            {
                var modelMatches = brandMatches
                    .Where(t => t.Model.Contains(modelo, StringComparison.OrdinalIgnoreCase) || modelo.Contains(t.Model, StringComparison.OrdinalIgnoreCase))
                    .ToList();

                if (modelMatches.Count == 1)
                {
                    return modelMatches[0];
                }
            }

            return null;
        }

        private async Task<int?> TryMatchOSVersionAsync(string? detectedCaption, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(detectedCaption))
            {
                return null;
            }

            // El agente ya manda el Caption sin el prefijo "Microsoft " (ver agente.ps1), pero se
            // repite el Replace aquí por si llega un payload de un agente más viejo.
            var normalized = detectedCaption.Replace("Microsoft ", "", StringComparison.OrdinalIgnoreCase).Trim();

            var osVersions = await _dbContext.OSVersions.ToListAsync(ct);
            var matches = osVersions
                .Where(o =>
                {
                    var display = $"{o.TypeSO} {o.Version}".Trim();
                    return normalized.Contains(display, StringComparison.OrdinalIgnoreCase)
                        || display.Contains(normalized, StringComparison.OrdinalIgnoreCase);
                })
                .ToList();

            return matches.Count == 1 ? matches[0].Id : null;
        }

        private async Task<int?> TryMatchRamAsync(int? detectedGB, CancellationToken ct)
        {
            if (!detectedGB.HasValue)
            {
                return null;
            }

            var rams = await _dbContext.Rams.ToListAsync(ct);
            var matches = rams.Where(r => ParseRamCapacityGb(r.Especification) == detectedGB.Value).ToList();

            return matches.Count == 1 ? matches[0].Id : null;
        }

        // Misma heurística tolerante que DesktopController.ParseRamCapacity (privado ahí) —
        // Especification es un catálogo de texto libre sembrado por SQL, no garantiza un formato
        // exacto "<numero>GB".
        private static int ParseRamCapacityGb(string especification)
        {
            var digits = new string((especification ?? string.Empty).TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digits, out var value) ? value : -1;
        }

        private static bool IsExpired(HardwareCaptureSession session) => DateTime.UtcNow - session.CreatedAtUtc > TokenLifetime;

        // Códigos del campo "Memory Device Type" de la especificación SMBIOS (DMTF). El catálogo
        // de esta app (RamType) solo distingue generación DDR2-DDR5, no el factor de forma
        // (soldada/LPDDR vs. módulo DIMM normal), así que los códigos LPDDR* se mapean a la
        // generación DDR equivalente — confirmado necesario con hardware real: una laptop con
        // RAM soldada LPDDR5 reporta SMBIOSMemoryType=35, no 34 (DDR5), y antes de este fix
        // quedaba sin match (RamType nunca se seleccionaba en el formulario).
        private static RamType? MapRamType(int? smbiosMemoryType) => smbiosMemoryType switch
        {
            20 or 21 => RamType.DDR2,  // DDR2 / DDR2 FB-DIMM
            24 => RamType.DDR3,        // DDR3
            26 => RamType.DDR4,        // DDR4
            29 => RamType.DDR3,        // LPDDR3
            30 => RamType.DDR4,        // LPDDR4 / LPDDR4X
            34 => RamType.DDR5,        // DDR5
            35 => RamType.DDR5,        // LPDDR5 / LPDDR5X
            _ => null
        };

        private static string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value))
            {
                return value;
            }

            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }

        public byte[] BuildInstallerScript(string baseUrl)
        {
            return HardwareCaptureAgentScript.BuildInstallerBat(baseUrl);
        }
    }
}
